// Fetches the API OpenAPI document and regenerates the frontend API layer.
//
// Run from the repo root: `mise run api:generate`
// Run from client/: `pnpm api` (or `pnpm api:generate`; `pnpm api:swagger` fetches only)
//
// API base URL resolution order:
//   1. API_BASE_URL environment variable
//   2. `aspire describe api --format Json --non-interactive` endpoint URL
//   3. http://localhost:5000
//
// The existing client/swagger.json is replaced atomically only after the fetched
// document validates as non-empty JSON with at least one path operation.
import { spawnSync } from "node:child_process";
import { readFileSync, renameSync, rmSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";

const CLIENT = resolve(import.meta.dirname, "..");
const REPO_ROOT = resolve(CLIENT, "..");
const SPEC_PATH = resolve(CLIENT, "swagger.json");
const DEFAULT_BASE_URL = "http://localhost:5000";
const SWAGGER_ONLY = process.argv.includes("--swagger-only");
const HTTP_METHODS = new Set(["get", "put", "post", "delete", "options", "head", "patch", "trace"]);

const normalizeBaseUrl = (value) => {
	const trimmed = value.trim();
	if (!trimmed) return null;

	try {
		const url = new URL(trimmed);
		if (url.protocol !== "http:" && url.protocol !== "https:") return null;
	} catch {
		return null;
	}

	return trimmed.replace(/\/+$/, "");
};

const parseJsonOutput = (raw) => {
	const trimmed = raw.trim();
	if (!trimmed) return null;

	try {
		return JSON.parse(trimmed);
	} catch {
		// Some Aspire CLI output can include human-readable lines around JSON.
	}

	const starts = [trimmed.indexOf("{"), trimmed.indexOf("[")].filter((index) => index >= 0);
	const first = starts.length ? Math.min(...starts) : -1;
	const last = Math.max(trimmed.lastIndexOf("}"), trimmed.lastIndexOf("]"));
	if (first < 0 || last <= first) return null;

	try {
		return JSON.parse(trimmed.slice(first, last + 1));
	} catch {
		return null;
	}
};

const findAspireEndpointUrl = (value) => {
	const urls = [];
	const seen = new Set();
	const queue = [value];

	while (queue.length) {
		const node = queue.shift();
		if (!node || typeof node !== "object" || seen.has(node)) continue;
		seen.add(node);

		if (Array.isArray(node)) {
			queue.push(...node);
			continue;
		}

		for (const field of ["endpoints", "urls"]) {
			if (!Array.isArray(node[field])) continue;
			for (const endpoint of node[field]) {
				if (!endpoint || typeof endpoint !== "object" || typeof endpoint.url !== "string") continue;
				const url = normalizeBaseUrl(endpoint.url);
				if (url) urls.push({ url, name: typeof endpoint.name === "string" ? endpoint.name.toLowerCase() : "" });
			}
		}

		for (const child of Object.values(node)) {
			if (child && typeof child === "object") queue.push(child);
		}
	}

	if (!urls.length) return null;

	// Prefer a plain HTTP endpoint when Aspire exposes both HTTP and HTTPS.
	return (urls.find((endpoint) => endpoint.url.startsWith("http://")) ?? urls.find((endpoint) => endpoint.name === "http") ?? urls[0]).url;
};

const discoverAspireBaseUrl = () => {
	const result = spawnSync("aspire", ["describe", "api", "--format", "Json", "--non-interactive"], {
		cwd: REPO_ROOT,
		encoding: "utf8",
		timeout: 15_000,
	});

	if (result.error || result.status !== 0) return null;

	const parsed = parseJsonOutput(result.stdout ?? "") ?? parseJsonOutput(result.stderr ?? "");
	if (!parsed) return null;

	return findAspireEndpointUrl(parsed);
};

const resolveBaseUrl = () => {
	const explicit = process.env.API_BASE_URL?.trim();
	if (explicit) {
		const normalized = normalizeBaseUrl(explicit);
		if (!normalized) {
			throw new Error(formatFailure([`${explicit} (invalid API_BASE_URL; expected an http:// or https:// URL)`], explicit));
		}
		return { url: normalized, source: "API_BASE_URL" };
	}

	const discovered = discoverAspireBaseUrl();
	if (discovered) {
		return { url: discovered, source: "Aspire discovery (aspire describe api --format Json --non-interactive)" };
	}

	return { url: DEFAULT_BASE_URL, source: "default (no Aspire API endpoint discovered)" };
};

const countOperations = (spec) => {
	if (!spec || typeof spec !== "object" || Array.isArray(spec)) return 0;
	if (!spec.paths || typeof spec.paths !== "object" || Array.isArray(spec.paths)) return 0;

	let operations = 0;
	for (const pathItem of Object.values(spec.paths)) {
		if (!pathItem || typeof pathItem !== "object" || Array.isArray(pathItem)) continue;
		for (const method of Object.keys(pathItem)) {
			if (HTTP_METHODS.has(method.toLowerCase())) operations += 1;
		}
	}

	return operations;
};

const validateSpec = (text) => {
	const trimmed = text?.trim() ?? "";
	if (!trimmed) return { ok: false, reason: "response body was empty" };

	let spec;
	try {
		spec = JSON.parse(trimmed);
	} catch (error) {
		return { ok: false, reason: `response was not valid JSON (${error instanceof Error ? error.message : String(error)})` };
	}

	const operations = countOperations(spec);
	if (operations === 0) return { ok: false, reason: "document has no paths with operations" };

	return { ok: true, operations };
};

const formatFailure = (attempts, baseUrl) =>
	[
		"Unable to update client/swagger.json.",
		"Attempted URL(s):",
		...attempts.map((attempt) => `  - ${attempt}`),
		`Resolved base URL: ${baseUrl}`,
		"Existing client/swagger.json was left unchanged.",
		"",
		"How to fix:",
		"  - Reuse an existing stack: aspire describe --non-interactive",
		"  - Or start Aspire: aspire start (use `aspire start --isolated` for a clean worktree stack)",
		"  - If the API uses another URL: API_BASE_URL=<api-http-url> mise run api:generate",
		"  - From client/: pnpm api (or pnpm api:swagger to fetch the spec only)",
	].join("\n");

const fetchSwagger = async () => {
	const { url: baseUrl, source } = resolveBaseUrl();
	const specUrl = `${baseUrl}/openapi/v1.json`;
	const tempPath = resolve(CLIENT, `.swagger.${process.pid}.tmp`);
	const attempts = [];

	console.log(`Using API base URL: ${baseUrl} (${source})`);
	console.log(`Fetching ${specUrl}`);

	try {
		let response;
		try {
			response = await fetch(specUrl, {
				headers: { accept: "application/json" },
				signal: AbortSignal.timeout(30_000),
			});
		} catch (error) {
			const detail = error instanceof Error ? (error.cause instanceof Error ? error.cause.message : error.message) : String(error);
			attempts.push(`${specUrl} (${detail})`);
			throw new Error(formatFailure(attempts, baseUrl), { cause: error });
		}

		if (!response.ok) {
			attempts.push(`${specUrl} (HTTP ${response.status} ${response.statusText})`.trim());
			throw new Error(formatFailure(attempts, baseUrl));
		}

		const text = await response.text();
		const validation = validateSpec(text);
		if (!validation.ok) {
			attempts.push(`${specUrl} (${validation.reason})`);
			throw new Error(formatFailure(attempts, baseUrl));
		}

		writeFileSync(tempPath, text, "utf8");
		const writtenValidation = validateSpec(readFileSync(tempPath, "utf8"));
		if (!writtenValidation.ok) {
			attempts.push(`${tempPath} (${writtenValidation.reason})`);
			throw new Error(formatFailure(attempts, baseUrl));
		}

		renameSync(tempPath, SPEC_PATH);
		console.log(`Saved ${specUrl} -> client/swagger.json (${validation.operations} operations)`);
	} finally {
		rmSync(tempPath, { force: true });
	}
};

const runStep = (label, command, args) => {
	console.log(`\n${label}...`);
	const result = spawnSync(command, args, { cwd: CLIENT, stdio: "inherit" });
	if (result.error) throw new Error(`${label} failed: ${result.error.message}`);
	if (result.status !== 0) throw new Error(`${label} failed with exit code ${result.status ?? 1}.`);
};

const main = async () => {
	await fetchSwagger();
	if (SWAGGER_ONLY) return;

	runStep("Generating types, transports, and schemas with orval", "pnpm", ["run", "api:orval"]);
	runStep("Generating remote functions", "pnpm", ["run", "api:remote"]);
	runStep("Formatting generated client", "pnpm", ["run", "format"]);
	console.log("\nAPI client generation complete.");
};

try {
	await main();
} catch (error) {
	console.error(`\nError: ${error instanceof Error ? error.message : String(error)}`);
	process.exitCode = 1;
}

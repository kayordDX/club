// Verifies the checked-in generated API client matches client/swagger.json
// without leaving any temporary output changes in the worktree.
//
// Run: `mise run api:check` (or `pnpm api:check` from client/)
import { spawnSync } from "node:child_process";
import { cpSync, existsSync, mkdtempSync, readdirSync, readFileSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { relative, resolve } from "node:path";

const CLIENT = resolve(import.meta.dirname, "..");
const GENERATED_DIRS = ["src/lib/api/generated", "src/lib/server/api/generated", "src/lib/server/api/schemas", "src/lib/api/remote"];

function listFiles(dir, base = dir) {
	if (!existsSync(dir)) return [];
	const files = [];
	for (const entry of readdirSync(dir, { withFileTypes: true }).toSorted((a, b) => a.name.localeCompare(b.name))) {
		const full = resolve(dir, entry.name);
		if (entry.isDirectory()) files.push(...listFiles(full, base));
		else if (entry.isFile()) files.push(relative(base, full).split("\\").join("/"));
	}
	return files;
}

function snapshotMap(dir) {
	const snapshot = new Map();
	for (const file of listFiles(dir)) {
		snapshot.set(file, readFileSync(resolve(dir, file), "utf8"));
	}
	return snapshot;
}

function compareSnapshots(expected, actual) {
	const changes = [];
	const expectedFiles = new Set(expected.keys());
	const actualFiles = new Set(actual.keys());

	for (const file of [...expectedFiles].toSorted()) {
		if (!actualFiles.has(file)) changes.push(`missing: ${file}`);
		else if (expected.get(file) !== actual.get(file)) changes.push(`changed: ${file}`);
	}
	for (const file of [...actualFiles].toSorted()) {
		if (!expectedFiles.has(file)) changes.push(`extra: ${file}`);
	}
	return changes;
}

function runStep(label, args) {
	const result = spawnSync("pnpm", args, { cwd: CLIENT, encoding: "utf8" });
	if (result.error) throw new Error(`${label} failed: ${result.error.message}`);
	if (result.status !== 0) {
		const output = `${result.stdout ?? ""}${result.stderr ?? ""}`.trim();
		throw new Error(`${label} failed with exit code ${result.status ?? 1}${output ? `:\n${output}` : ""}`);
	}
}

const snapshotRoot = mkdtempSync(resolve(tmpdir(), "club-api-drift-"));
const snapshots = GENERATED_DIRS.map((dir) => {
	const source = resolve(CLIENT, dir);
	const target = resolve(snapshotRoot, dir);
	const existed = existsSync(source);
	if (existed) cpSync(source, target, { recursive: true });
	return { dir, source, target, existed, map: existed ? snapshotMap(source) : new Map() };
});

let restored = false;
function restoreSnapshots() {
	if (restored) return;
	restored = true;
	for (const { source, target, existed } of snapshots) {
		rmSync(source, { recursive: true, force: true });
		if (existed && existsSync(target)) cpSync(target, source, { recursive: true });
	}
	rmSync(snapshotRoot, { recursive: true, force: true });
}

for (const [signal, code] of [
	["SIGINT", 130],
	["SIGTERM", 143],
]) {
	process.once(signal, () => {
		restoreSnapshots();
		process.exit(code);
	});
}

try {
	runStep("Generating types, transports, and schemas with orval", ["run", "api:orval"]);
	runStep("Generating remote functions", ["run", "api:remote"]);
	runStep("Formatting generated client", ["exec", "rsvelte", "format", ...GENERATED_DIRS]);

	const drift = [];
	for (const { dir, source, map } of snapshots) {
		const actual = snapshotMap(source);
		for (const change of compareSnapshots(map, actual)) drift.push(`${dir}: ${change}`);
	}

	if (drift.length) {
		console.error("Generated client is out of sync with client/swagger.json:");
		for (const item of drift) console.error(`  ${item}`);
		console.error(
			"Regenerate outputs from the checked-in spec with `pnpm --dir client run api:orval && pnpm --dir client run api:remote && pnpm --dir client run format`, or run `mise run api:generate` (requires a running API) if the API contract itself changed."
		);
		process.exitCode = 1;
	} else {
		const files = snapshots.reduce((count, { map }) => count + map.size, 0);
		console.log(`Generated client matches client/swagger.json (${files} files across ${GENERATED_DIRS.length} generated directories).`);
	}
} catch (error) {
	console.error(`Error: ${error instanceof Error ? error.message : String(error)}`);
	process.exitCode = 1;
} finally {
	restoreSnapshots();
}

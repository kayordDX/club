// Dependency-free documentation link checker for first-party Markdown files.
// Run from the repository root: `mise run check:docs` or `node tools/check-docs.mjs`
import { existsSync, readdirSync, readFileSync, statSync } from "node:fs";
import { dirname, relative, resolve, sep } from "node:path";

const REPO_ROOT = resolve(import.meta.dirname, "..");
const ROOTS = [
	"AGENTS.md",
	"README.md",
	"GLOSSARY.md",
	"docs",
	".agents/skills",
	"client/README.md",
	"client/e2e/README.md",
	"Club.Tests/IntegrationTests/README.md",
	".github/PULL_REQUEST_TEMPLATE.md",
];

function collectMarkdown(path, files) {
	if (!existsSync(path)) return;
	const stats = statSync(path);
	if (stats.isFile()) {
		if (path.endsWith(".md")) files.push(path);
		return;
	}
	if (!stats.isDirectory()) return;

	for (const entry of readdirSync(path, { withFileTypes: true }).toSorted((a, b) => a.name.localeCompare(b.name))) {
		if (entry.name === "node_modules" || entry.name.startsWith(".")) continue;
		collectMarkdown(resolve(path, entry.name), files);
	}
}

function maskRange(chars, start, end) {
	for (let i = start; i < end; i += 1) {
		if (chars[i] !== "\n") chars[i] = " ";
	}
}

function maskCode(text) {
	const chars = text.split("");
	const lines = text.split("\n");
	let offset = 0;
	let fence = null;

	for (const line of lines) {
		const lineStart = offset;
		const lineEnd = offset + line.length;
		offset = lineEnd + 1;

		if (fence) {
			maskRange(chars, lineStart, lineEnd);
			if (new RegExp(`^\\s*${fence.char}{${fence.length},}\\s*$`).test(line)) fence = null;
			continue;
		}

		const marker = line.match(/^\s*(`{3,}|~{3,})/);
		if (marker) {
			fence = { char: marker[1][0], length: marker[1].length };
			maskRange(chars, lineStart, lineEnd);
		}
	}

	const masked = chars.join("");
	// Mask inline code spans, including spans that wrap across lines.
	return masked.replace(/(`+)([\s\S]*?)\1/g, (match) => match.replace(/[^\n]/g, " "));
}

function lineNumberAt(text, index) {
	let line = 1;
	for (let i = 0; i < index; i += 1) {
		if (text[i] === "\n") line += 1;
	}
	return line;
}

function parseDestination(text, start) {
	let i = start;
	while (i < text.length && (text[i] === " " || text[i] === "\t")) i += 1;
	if (i >= text.length) return null;

	if (text[i] === "<") {
		const end = text.indexOf(">", i + 1);
		if (end < 0 || text.slice(i + 1, end).includes("\n")) return null;
		return { destination: text.slice(i + 1, end), end: end + 1 };
	}

	let depth = 1;
	let j = i;
	while (j < text.length) {
		const char = text[j];
		if (char === "\\") {
			j += 2;
			continue;
		}
		if (char === "(") depth += 1;
		if (char === ")") {
			depth -= 1;
			if (depth === 0) break;
		}
		if (char === "\n" && depth === 1) return null;
		j += 1;
	}
	if (depth !== 0) return null;

	const raw = text.slice(i, j).trim();
	const destination = raw.split(/\s+/)[0];
	return { destination, end: j + 1 };
}

function extractLinks(text) {
	const masked = maskCode(text);
	const links = [];
	const referenceDefinitions = /^\s{0,3}\[[^\]\n]+\]:\s*(<[^>\n]+>|\S+)/gm;
	for (const match of masked.matchAll(referenceDefinitions)) {
		const raw = match[1];
		const destination = raw.startsWith("<") ? raw.slice(1, -1) : raw;
		links.push({ destination, line: lineNumberAt(masked, match.index) });
	}

	let index = 0;
	while ((index = masked.indexOf("](", index)) !== -1) {
		const line = lineNumberAt(masked, index);
		let escaped = false;
		for (let i = index - 1; i >= 0 && masked[i] === "\\"; i -= 1) escaped = !escaped;
		if (!escaped) {
			const parsed = parseDestination(masked, index + 2);
			if (parsed) {
				links.push({ destination: parsed.destination, line });
				index = parsed.end;
				continue;
			}
		}
		index += 2;
	}

	return links;
}

function shouldSkip(destination) {
	const value = destination.trim();
	if (!value || value.startsWith("#") || value.startsWith("//")) return true;
	if (/^[a-zA-Z][a-zA-Z0-9+.-]*:/.test(value)) return true;
	return false;
}

function resolveLink(file, destination) {
	const withoutFragment = destination.split("#")[0].split("?")[0];
	if (!withoutFragment) return null;
	let decoded = withoutFragment;
	try {
		decoded = decodeURIComponent(withoutFragment);
	} catch {
		// Keep the raw path when it is not valid percent-encoded text.
	}
	if (decoded.startsWith("/")) return resolve(REPO_ROOT, `.${decoded}`);
	return resolve(dirname(file), decoded);
}

function main() {
	const files = [];
	for (const root of ROOTS) collectMarkdown(resolve(REPO_ROOT, root), files);
	const uniqueFiles = [...new Set(files)].toSorted();

	let linkCount = 0;
	const broken = [];
	for (const file of uniqueFiles) {
		const text = readFileSync(file, "utf8");
		for (const link of extractLinks(text)) {
			if (shouldSkip(link.destination)) continue;
			linkCount += 1;
			const resolved = resolveLink(file, link.destination);
			if (!resolved || !existsSync(resolved)) {
				broken.push({
					file: relative(REPO_ROOT, file).split(sep).join("/"),
					line: link.line,
					destination: link.destination,
				});
			}
		}
	}

	if (broken.length) {
		console.error(`Broken documentation links (${broken.length}):`);
		for (const item of broken) {
			console.error(`  ${item.file}:${item.line}: ${item.destination}`);
		}
		process.exitCode = 1;
		return;
	}

	console.log(`Checked ${uniqueFiles.length} Markdown files and ${linkCount} local links; no broken links.`);
}

main();

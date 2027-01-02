// Scaffolds a FastEndpoints slice and its integration test skeleton.
// Run from the repository root: mise run new:endpoint -- <Feature> <Action>
import { existsSync, mkdirSync, readdirSync, readFileSync, statSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";

const REPO_ROOT = resolve(import.meta.dirname, "..");
const PASCAL_CASE = /^[A-Z][A-Za-z0-9]*$/;

function fail(message) {
	console.error(`Error: ${message}`);
	process.exit(1);
}

const [feature, action, ...extra] = process.argv.slice(2);
if (!feature || !action || extra.length > 0) {
	fail("Usage: mise run new:endpoint -- <Feature> <Action>");
}
if (!PASCAL_CASE.test(feature)) {
	fail(`Feature must be a PascalCase identifier (letters and digits, starting uppercase): ${feature}`);
}
if (!PASCAL_CASE.test(action)) {
	fail(`Action must be a PascalCase identifier (letters and digits, starting uppercase): ${action}`);
}

const featureDir = resolve(REPO_ROOT, "Club.Api/Features", feature);
const actionDir = resolve(featureDir, action);
const testFeatureDir = resolve(REPO_ROOT, "Club.Tests/IntegrationTests/Features", feature);
const testFile = resolve(testFeatureDir, `${feature}${action}Tests.cs`);

for (const [path, kind] of [
	[featureDir, "feature folder"],
	[testFeatureDir, "test feature folder"],
]) {
	if (existsSync(path) && !statSync(path).isDirectory()) {
		fail(`Refusing to use existing ${kind} that is not a directory: ${path}`);
	}
}
if (existsSync(actionDir)) {
	fail(`Refusing to overwrite existing endpoint folder: ${actionDir}`);
}
if (existsSync(testFile)) {
	fail(`Refusing to overwrite existing test file: ${testFile}`);
}

function kebab(name) {
	return name
		.replace(/([A-Z]+)([A-Z][a-z])/g, "$1-$2")
		.replace(/([a-z0-9])([A-Z])/g, "$1-$2")
		.toLowerCase();
}

function pluralize(name) {
	if (/[^aeiou]y$/.test(name)) return `${name.slice(0, -1)}ies`;
	if (/(s|x|z|ch|sh)$/.test(name)) return `${name}es`;
	return `${name}s`;
}

function entityNames() {
	const entitiesDir = resolve(REPO_ROOT, "Club.Api/Entities");
	return new Set(
		readdirSync(entitiesDir)
			.filter((file) => file.endsWith(".cs"))
			.map((file) => file.slice(0, -3))
	);
}

function existingTestNamespace(dir) {
	if (!existsSync(dir)) return null;
	const files = readdirSync(dir)
		.filter((file) => file.endsWith(".cs"))
		.toSorted();
	for (const file of files) {
		const match = readFileSync(resolve(dir, file), "utf8").match(/^namespace\s+([A-Za-z0-9_.]+)\s*;/m);
		if (match) return match[1];
	}
	return null;
}

// Match an existing feature test folder's namespace when present; otherwise pluralize entity names
// because namespaces named after a singular entity shadow Club.Entities.<Entity> in sibling namespaces.
const testNamespace =
	existingTestNamespace(testFeatureDir) ??
	`IntegrationTests.Features.${entityNames().has(feature) ? pluralize(feature) : feature}`;
const requestName = `${feature}${action}Request`;
const endpointName = `${feature}${action}`;
const route = `/${kebab(feature)}/${kebab(action)}`;

const endpointSource = `using Club.Data;

namespace Club.Features.${feature}.${action};

public class Endpoint(AppDbContext db) : Endpoint<${requestName}>
{
    public override void Configure()
    {
        // TODO: Replace this placeholder route, verb, and response with the real contract.
        Get("${route}");
        Description(x => x.WithName("${endpointName}"));
        // TODO: Confirm auth. Endpoints require authentication by default. Use
        // Policies(Constants.Policy.Manager) for facility-manager endpoints, or AllowAnonymous() when public.
    }

    public override async Task HandleAsync(${requestName} req, CancellationToken ct)
    {
        // TODO: Implement the action with db and req; validate domain rules and return DTOs rather than entities.
        _ = db;
        _ = req;
        await Send.NoContentAsync(ct);
    }
}
`;

const requestSource = `namespace Club.Features.${feature}.${action};

public class ${requestName}
{
    // TODO: Add request properties. Use a Validator<${requestName}> for request-shape validation
    // that should return a consistent 400 and appear in OpenAPI.
}
`;

const testSource = `namespace ${testNamespace};

[Collection("AppFixture collection")]
public class ${feature}${action}Tests(AppFixture app)
{
    [Fact]
    public async Task ${feature}${action}_RespondsToPlaceholderRoute()
    {
        // TODO: Replace this smoke test with arrange/act/assert coverage for the endpoint behaviour.
        using var response = await app.Client.GetAsync("${route}", app.Context.CancellationToken);

        response.IsSuccessStatusCode.ShouldBeTrue();
    }
}
`;

mkdirSync(actionDir, { recursive: true });
mkdirSync(testFeatureDir, { recursive: true });
writeFileSync(resolve(actionDir, "Endpoint.cs"), endpointSource);
writeFileSync(resolve(actionDir, `${requestName}.cs`), requestSource);
writeFileSync(testFile, testSource);

console.log(`Created endpoint slice ${feature}/${action}:`);
console.log(`  Club.Api/Features/${feature}/${action}/Endpoint.cs`);
console.log(`  Club.Api/Features/${feature}/${action}/${requestName}.cs`);
console.log(`  Club.Tests/IntegrationTests/Features/${feature}/${feature}${action}Tests.cs`);

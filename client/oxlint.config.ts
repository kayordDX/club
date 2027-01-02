export default {
	env: {
		browser: true,
		node: true,
	},
	ignorePatterns: ["src/lib/api/generated/**", "src/lib/api/remote/**", "src/lib/server/api/generated/**"],
	overrides: [
		{
			files: ["**/*.test.ts", "e2e/**/*.ts"],
			rules: {
				// Browser tests and E2E retries/multi-step flows await sequentially by design.
				"no-await-in-loop": "off",
			},
		},
	],
	categories: {
		suspicious: "warn",
		perf: "warn",
	},
	rules: {
		"no-undef": "off",
		"no-unused-vars": [
			"error",
			{
				argsIgnorePattern: "^_",
				varsIgnorePattern: "^_",
			},
		],
		"@typescript-eslint/no-unused-vars": [
			"error",
			{
				argsIgnorePattern: "^_",
				varsIgnorePattern: "^_",
			},
		],
		"@typescript-eslint/no-explicit-any": "error",
		"svelte/no-at-html-tags": "error",
		"svelte/no-inspect": "warn",
		"svelte/no-inner-declarations": "error",
		"svelte/no-top-level-browser-globals": "error",
		"svelte/no-useless-children-snippet": "error",
		"svelte/no-useless-mustaches": "error",
		"svelte/prefer-writable-derived": "error",
		"svelte/require-each-key": "error",
	},
};

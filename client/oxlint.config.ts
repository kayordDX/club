import svelteRecommended from "eslint-plugin-svelte/lib/configs/flat/recommended.js";
import { svelteRules } from "@rsvelte/rsvelte/eslint-plugin/rules-by-scope";

const recommendedSvelteRules = Object.fromEntries(
	Object.entries(Object.assign({}, ...svelteRecommended.map((config) => config.rules ?? {}))).filter(([name]) => name in svelteRules)
);

export default {
	env: {
		browser: true,
		node: true,
	},
	ignorePatterns: ["src/lib/api/generated/**", "src/lib/api/remote/**", "src/lib/server/api/generated/**"],
	rules: {
		...recommendedSvelteRules,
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
		"svelte/no-top-level-browser-globals": "error",
	},
};

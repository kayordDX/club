import { QueryClient } from "@tanstack/svelte-query";

/** QueryClient for component tests: retries are disabled so failures surface immediately. */
export function createTestQueryClient(): QueryClient {
	return new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
}

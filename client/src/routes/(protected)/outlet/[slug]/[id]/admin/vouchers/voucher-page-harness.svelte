<script lang="ts">
	import { QueryClientProvider } from "@tanstack/svelte-query";
	import VouchersPage from "./+page.svelte";
	import { createTestQueryClient } from "#lib/components/testing/query-client.js";
	const client = createTestQueryClient();
</script>

<QueryClientProvider {client}><VouchersPage /></QueryClientProvider>

<script lang="ts">
	import { QueryClientProvider } from "@tanstack/svelte-query";
	import PaymentPage from "./+page.svelte";
	import { createTestQueryClient } from "#lib/components/testing/query-client.js";

	const client = createTestQueryClient();
</script>

<QueryClientProvider {client}><PaymentPage /></QueryClientProvider>

<script lang="ts">
	import { QueryClientProvider } from "@tanstack/svelte-query";
	import type { ComponentProps } from "svelte";
	import PaymentResultCard from "../payment-result-card.svelte";
	import { createTestQueryClient } from "./query-client.js";

	let props: ComponentProps<typeof PaymentResultCard> = $props();
	const client = createTestQueryClient();
</script>

<QueryClientProvider {client}><PaymentResultCard {...props} /></QueryClientProvider>

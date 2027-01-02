<script lang="ts">
	import { QueryClientProvider } from "@tanstack/svelte-query";
	import BookingPayments from "../booking-payments.svelte";
	import type { ComponentProps } from "svelte";
	import { createTestQueryClient } from "./query-client.js";
	let props: ComponentProps<typeof BookingPayments> = $props();
	const client = createTestQueryClient();
</script>

<QueryClientProvider {client}><BookingPayments {...props} /></QueryClientProvider>

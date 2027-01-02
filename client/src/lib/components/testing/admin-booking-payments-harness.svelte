<script lang="ts">
	import { QueryClientProvider } from "@tanstack/svelte-query";
	import AdminBookingPayments from "../admin-booking-payments.svelte";
	import type { ComponentProps } from "svelte";
	import { createTestQueryClient } from "./query-client.js";
	let props: ComponentProps<typeof AdminBookingPayments> = $props();
	const client = createTestQueryClient();
</script>

<QueryClientProvider {client}><AdminBookingPayments {...props} /></QueryClientProvider>

<script lang="ts">
	import { QueryClientProvider } from "@tanstack/svelte-query";
	import BookingSuccessfulPayments from "../booking/booking-successful-payments.svelte";
	import { createTestQueryClient } from "./query-client.js";

	let { bookingId }: { bookingId: number } = $props();
	const client = createTestQueryClient();
</script>

<QueryClientProvider {client}><BookingSuccessfulPayments {bookingId} /></QueryClientProvider>

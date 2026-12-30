<script lang="ts">
	import type { ResolvedPathname } from "$app/types";
	import { createPlayers } from "#lib/booking/players.js";
	import type { BookingFormSubmitHandler } from "#lib/booking/schema.js";
	import BookingDetailsForm from "#lib/components/booking/BookingDetailsForm.svelte";

	let { onSubmit, movable = false, playerCount = 4 }: { onSubmit: BookingFormSubmitHandler; movable?: boolean; playerCount?: number } = $props();
	let moved = $state(false);
</script>

{#if movable}<button type="button" onclick={() => (moved = !moved)}>Move slot</button>{/if}

<BookingDetailsForm
	title="Book players"
	description="Test multi-player booking"
	submitLabel="Save changes"
	submittingLabel="Saving..."
	isSubmitting={false}
	backHref={"/bookings" as ResolvedPathname}
	backLabel="Back"
	slotId={moved ? "slot-2" : "slot-1"}
	facilityId={1}
	date="2026-08-02"
	dateLabel="2026-08-02"
	initialPlayers={createPlayers(playerCount)}
	initialExtras={[]}
	availableContracts={moved
		? [{ id: 45, contractName: "Destination", description: "Destination 18", price: 120 }]
		: [
				{ id: 40, contractName: "Member", description: "Member 18", price: 100 },
				{ id: 41, contractName: "Visitor", description: "Visitor 18", price: 150 },
			]}
	authorizedAvailability
	slotAvailability={{ total: 4, booked: 0, startDatetime: "2026-08-02T10:00:00Z" }}
	{onSubmit}
/>

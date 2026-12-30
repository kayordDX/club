<script lang="ts">
	import { Empty } from "@kayord/ui";
	import { TicketXIcon } from "@lucide/svelte";
	import type { ResolvedPathname } from "$app/types";
	import type { AdminSlotGetAllResponse } from "#lib/api/index.js";
	import AdminSlot from "./admin-slot.svelte";
	import AvailabilityGrid from "./availability-grid.svelte";
	import SlotFilters from "./slot-filters.svelte";

	type SlotCreationAction = (..._args: [string, string]) => void;
	type Props = {
		slots: AdminSlotGetAllResponse[];
		selectedDate: string;
		onCreateBooking: SlotCreationAction;
		bookingHref: (..._args: [number]) => ResolvedPathname;
	};

	let { slots, selectedDate, onCreateBooking, bookingHref }: Props = $props();
	let selectedSlotId = $state<string | null>(null);
</script>

<div class="space-y-4">
	<SlotFilters {slots}>
		{#snippet children({ filteredSlots })}
			{#if filteredSlots.length === 0}
				<Empty.Root class="rounded-xl border border-dashed">
					<Empty.Header>
						<Empty.Media variant="icon"><TicketXIcon /></Empty.Media>
						<Empty.Title>No Slots Available</Empty.Title>
						<Empty.Description>Try another date or adjust the filters.</Empty.Description>
					</Empty.Header>
				</Empty.Root>
			{:else}
				{@const selectedSlot = filteredSlots.find((slot) => slot.id === selectedSlotId) as AdminSlotGetAllResponse | undefined}
				<AvailabilityGrid admin slots={filteredSlots} selectedSlotId={selectedSlot ? selectedSlot.id : null} onSelect={(slotId) => (selectedSlotId = slotId)} />

				{#if selectedSlot}
					<div class="pt-1">
						<AdminSlot slot={selectedSlot} {selectedDate} {onCreateBooking} {bookingHref} />
					</div>
				{:else}
					<p class="text-muted-foreground px-1 text-sm">Select a court and time above to manage bookings or create one.</p>
				{/if}
			{/if}
		{/snippet}
	</SlotFilters>
</div>

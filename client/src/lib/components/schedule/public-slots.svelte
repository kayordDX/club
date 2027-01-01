<script lang="ts">
	import { onMount } from "svelte";
	import { Empty } from "@kayord/ui";
	import { TicketXIcon } from "@lucide/svelte";
	import type { SlotGetAllResponse } from "#lib/api/index.js";
	import AvailabilityGrid from "./availability-grid.svelte";
	import PublicSlot from "./public-slot.svelte";
	import type { ScheduleView } from "./schedule-view.js";
	import SlotFilters from "./slot-filters.svelte";

	type Props = {
		slots: SlotGetAllResponse[];
		selectedDate: string;
		onBook: (..._args: [string, number, string]) => void;
	};

	let { slots, selectedDate, onBook }: Props = $props();
	let selectedSlotId = $state<string | null>(null);
	let view = $state<ScheduleView>("grid");

	onMount(() => {
		if (window.matchMedia("(max-width: 767px)").matches) view = "cards";
	});
</script>

<div class="space-y-4">
	<SlotFilters {slots} bind:view slotLabel="tee time" allSlotsLabel="All tee times" placeLabel="places">
		{#snippet children({ filteredSlots, availableSlots })}
			{#if filteredSlots.length === 0 || availableSlots.length === 0}
				<Empty.Root class="rounded-xl border border-dashed">
					<Empty.Header>
						<Empty.Media variant="icon"><TicketXIcon /></Empty.Media>
						<Empty.Title>No tee times available</Empty.Title>
						<Empty.Description>Try another date or adjust the filters.</Empty.Description>
					</Empty.Header>
				</Empty.Root>
			{/if}

			{#if filteredSlots.length > 0}
				{#if view === "cards"}
					<div class="grid grid-cols-[repeat(auto-fill,minmax(min(100%,22rem),1fr))] items-start gap-4">
						{#each filteredSlots as slot (slot.id)}
							<PublicSlot slot={slot as SlotGetAllResponse} {selectedDate} {onBook} />
						{/each}
					</div>
				{:else}
					{const selectedSlot = $derived(filteredSlots.find((slot) => slot.id === selectedSlotId) as SlotGetAllResponse | undefined)}
					<AvailabilityGrid slots={filteredSlots} selectedSlotId={selectedSlot ? selectedSlot.id : null} onSelect={(slotId) => (selectedSlotId = slotId)} />

					{#if selectedSlot}
						<div class="pt-1">
							<PublicSlot slot={selectedSlot} {selectedDate} {onBook} />
						</div>
					{:else if availableSlots.length > 0}
						<p class="text-muted-foreground px-1 text-sm">Select an available court and tee time above to see booking details.</p>
					{/if}
				{/if}
			{/if}
		{/snippet}
	</SlotFilters>
</div>

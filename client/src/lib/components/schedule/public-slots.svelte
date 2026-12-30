<script lang="ts">
	import { Empty } from "@kayord/ui";
	import { TicketXIcon } from "@lucide/svelte";
	import type { SlotGetAllResponse } from "#lib/api/index.js";
	import PublicSlot from "./public-slot.svelte";
	import SlotFilters from "./slot-filters.svelte";

	type Props = {
		slots: SlotGetAllResponse[];
		selectedDate: string;
		onBook: (..._args: [string, number, string]) => void;
	};

	let { slots, selectedDate, onBook }: Props = $props();
</script>

<div class="space-y-4">
	<SlotFilters {slots}>
		{#snippet children({ filteredSlots, availableSlots })}
			{#if filteredSlots.length === 0 || availableSlots.length === 0}
				<Empty.Root class="rounded-xl border border-dashed">
					<Empty.Header>
						<Empty.Media variant="icon"><TicketXIcon /></Empty.Media>
						<Empty.Title>No Slots Available</Empty.Title>
						<Empty.Description>Try another date or adjust the filters.</Empty.Description>
					</Empty.Header>
				</Empty.Root>
			{/if}

			<div class="grid grid-cols-[repeat(auto-fill,minmax(min(100%,22rem),1fr))] items-start gap-4">
				{#each filteredSlots as slot (slot.id)}
					<PublicSlot slot={slot as SlotGetAllResponse} {selectedDate} {onBook} />
				{/each}
			</div>
		{/snippet}
	</SlotFilters>
</div>

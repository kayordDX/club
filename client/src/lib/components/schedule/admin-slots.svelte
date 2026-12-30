<script lang="ts">
	import { Empty } from "@kayord/ui";
	import { TicketXIcon } from "@lucide/svelte";
	import type { ResolvedPathname } from "$app/types";
	import type { AdminSlotGetAllResponse } from "#lib/api/index.js";
	import AdminSlot from "./admin-slot.svelte";
	import SlotFilters from "./slot-filters.svelte";

	type SlotCreationAction = (..._args: [string, string]) => void;
	type Props = {
		slots: AdminSlotGetAllResponse[];
		selectedDate: string;
		onCreateBooking: SlotCreationAction;
		bookingHref: (..._args: [number]) => ResolvedPathname;
	};

	let { slots, selectedDate, onCreateBooking, bookingHref }: Props = $props();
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
			{/if}

			<div class="grid grid-cols-[repeat(auto-fill,minmax(min(100%,22rem),1fr))] items-start gap-4">
				{#each filteredSlots as slot (slot.id)}
					<AdminSlot slot={slot as AdminSlotGetAllResponse} {selectedDate} {onCreateBooking} {bookingHref} />
				{/each}
			</div>
		{/snippet}
	</SlotFilters>
</div>

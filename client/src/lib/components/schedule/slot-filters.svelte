<script lang="ts">
	import type { Snippet } from "svelte";
	import { type AdminSlotGetAllResponse, type SlotGetAllResponse } from "#lib/api/index.js";
	import { Button, Select, Separator } from "@kayord/ui";
	import { FunnelIcon, Grid2x2Icon, LayoutListIcon } from "@lucide/svelte";
	import type { ScheduleView } from "./schedule-view.js";

	type ScheduleSlot = SlotGetAllResponse | AdminSlotGetAllResponse;
	type FilteredSlot = { filteredSlots: ScheduleSlot[]; availableSlots: ScheduleSlot[] };

	type Props = {
		slots: ScheduleSlot[];
		children: Snippet<[FilteredSlot]>;
		view?: ScheduleView;
		slotLabel?: string;
		allSlotsLabel?: string;
		placeLabel?: string;
	};

	let { slots, children, view = $bindable("grid"), slotLabel = "time slot", allSlotsLabel = "All slots", placeLabel = "spaces" }: Props = $props();
	let selectedResource = $state<string | null>(null);
	let minimumAvailable = $state("0");

	const maxCapacity = $derived(slots.reduce((max, slot) => Math.max(max, slot.total), 1));
	const availabilityLabel = (minimum: number) => (minimum === 1 ? "Available only" : `${minimum}+ ${placeLabel} available`);
	const isBookable = (slot: ScheduleSlot) => slot.isAvailable && slot.isEnabled && slot.total > slot.booked;
	const resourceName = (slot: ScheduleSlot) => slot.resourceName?.trim() || "Other";
	const resources = $derived([...new Set(slots.map(resourceName))].toSorted((a, b) => a.localeCompare(b, undefined, { numeric: true })));
	// A different day or facility may no longer offer the selected resource.
	const activeResource = $derived(selectedResource !== null && resources.includes(selectedResource) ? selectedResource : null);
	const filteredSlots = $derived(
		slots.filter(
			(slot) =>
				(activeResource === null || resourceName(slot) === activeResource) &&
				(Number(minimumAvailable) === 0 || (isBookable(slot) && slot.total - slot.booked >= Number(minimumAvailable)))
		)
	);
	const availableSlots = $derived(filteredSlots.filter(isBookable));
</script>

<div class="bg-muted/30 flex flex-wrap items-center gap-3 rounded-xl border p-2">
	<FunnelIcon class="text-muted-foreground size-4" />
	<div class="h-5">
		<Separator orientation="vertical" class="h-full" />
	</div>
	{#if resources.length > 1}
		<div class="flex flex-wrap items-center gap-2" role="group" aria-label="Filter by tee, court or lane">
			<Button
				size="sm"
				class="min-h-11"
				variant={activeResource === null ? "default" : "outline"}
				aria-pressed={activeResource === null}
				onclick={() => (selectedResource = null)}
			>
				All
			</Button>
			{#each resources as resource (resource)}
				<Button
					size="sm"
					class="min-h-11"
					variant={activeResource === resource ? "default" : "outline"}
					aria-pressed={activeResource === resource}
					onclick={() => (selectedResource = resource)}
				>
					{resource}
				</Button>
			{/each}
		</div>
		<div class="h-5">
			<Separator orientation="vertical" class="h-full" />
		</div>
	{/if}

	<Select.Root type="single" bind:value={minimumAvailable}>
		<Select.Trigger class="h-11" aria-label="Filter by availability">
			{minimumAvailable === "0" ? allSlotsLabel : availabilityLabel(Number(minimumAvailable))}
		</Select.Trigger>
		<Select.Content>
			<Select.Item value="0" label={allSlotsLabel} />
			{#each Array.from({ length: maxCapacity }, (_, i) => i + 1) as minimum (minimum)}
				<Select.Item value={String(minimum)} label={availabilityLabel(minimum)} />
			{/each}
		</Select.Content>
	</Select.Root>

	<div class="ml-auto flex items-center gap-1" role="group" aria-label="Schedule view">
		<Button size="sm" class="min-h-11" variant={view === "grid" ? "default" : "outline"} aria-pressed={view === "grid"} onclick={() => (view = "grid")}>
			<Grid2x2Icon class="size-3.5" />
			Grid
		</Button>
		<Button size="sm" class="min-h-11" variant={view === "cards" ? "default" : "outline"} aria-pressed={view === "cards"} onclick={() => (view = "cards")}>
			<LayoutListIcon class="size-3.5" />
			Cards
		</Button>
	</div>
</div>

<p class="text-muted-foreground text-sm" role="status">
	{filteredSlots.length}
	{filteredSlots.length === 1 ? slotLabel : `${slotLabel}s`}{activeResource === null ? "" : ` · ${activeResource}`}
	{` · ${availableSlots.length} available`}
</p>

{@render children({ filteredSlots, availableSlots })}

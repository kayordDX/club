<script lang="ts">
	import type { AdminSlotGetAllResponse, SlotGetAllResponse } from "#lib/api/index.js";
	import { formatTime } from "#lib/booking/format.js";
	import { CircleDotIcon } from "@lucide/svelte";

	type ScheduleSlot = SlotGetAllResponse | AdminSlotGetAllResponse;

	type Props = {
		slots: ScheduleSlot[];
		selectedSlotId: string | null;
		onSelect: (_slotId: string) => void;
		admin?: boolean;
	};

	let { slots, selectedSlotId, onSelect, admin = false }: Props = $props();

	const resourceName = (slot: ScheduleSlot) => slot.resourceName?.trim() || "Other";

	const sortedSlots = $derived(slots.toSorted((a, b) => new Date(a.startDatetime).getTime() - new Date(b.startDatetime).getTime()));
	const times = $derived([
		...new Map(
			sortedSlots.map((slot) => [
				slot.startDatetime,
				{
					key: slot.startDatetime,
					label: formatTime(slot.startDatetime),
					endLabel: formatTime(slot.endDatetime),
				},
			])
		).values(),
	]);
	const resources = $derived([...new Set(sortedSlots.map(resourceName))].toSorted((a, b) => a.localeCompare(b, undefined, { numeric: true })));
	const slotMap = $derived(new Map(sortedSlots.map((slot) => [`${resourceName(slot)}|${slot.startDatetime}`, slot])));

	const availableCount = (slot: ScheduleSlot) => Math.max(0, slot.total - slot.booked);
	const isBookable = (slot: ScheduleSlot) => slot.isAvailable && slot.isEnabled && availableCount(slot) > 0;
	const isDisabled = (slot: ScheduleSlot) => !slot.isEnabled;
	const statusText = (slot: ScheduleSlot, available: number) => {
		if (isDisabled(slot)) return "closed";
		if (!slot.isAvailable && available > 0) return "unavailable";
		if (available <= 0) return "fully booked";
		return admin ? `${available} of ${slot.total} available` : `${available} of ${slot.total} places available`;
	};

	function cellPrimary(slot: ScheduleSlot, available: number) {
		if (isDisabled(slot)) return "Closed";
		if (!slot.isAvailable && available > 0) return "Unavailable";
		if (available <= 0) return "Full";
		return admin ? `${available} free` : `${available} left`;
	}

	function cellSecondary(slot: ScheduleSlot, available: number) {
		if (isDisabled(slot)) return "Unavailable";
		if (!slot.isAvailable && available > 0) return "—";
		if (available <= 0) return `${slot.booked}/${slot.total} booked`;
		return admin ? `${slot.booked}/${slot.total} booked` : "Available";
	}

	function cellClasses(slot: ScheduleSlot, available: number, selected: boolean) {
		const base =
			"flex w-full min-w-28 flex-col items-center justify-center gap-0.5 rounded-lg border px-2 py-2 text-center transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring/60";
		const state = isBookable(slot)
			? "border-emerald-500/30 bg-emerald-500/10 text-emerald-700 hover:border-emerald-500/60 hover:bg-emerald-500/20 dark:text-emerald-300"
			: isDisabled(slot) || !slot.isAvailable
				? "border-border bg-muted/40 text-muted-foreground hover:bg-muted/60"
				: "border-destructive/25 bg-destructive/10 text-destructive hover:bg-destructive/15";
		return [base, state, selected && "border-primary ring-primary ring-2 ring-offset-1 ring-offset-background"];
	}
</script>

<div class="space-y-2">
	<div class="w-full max-w-full min-w-0 overflow-x-auto rounded-xl border" data-testid="availability-grid">
		<table class="w-full border-collapse text-sm">
			<thead>
				<tr class="bg-muted/40 border-b">
					<th
						scope="col"
						class="bg-muted/95 text-muted-foreground sticky left-0 z-20 w-20 min-w-20 px-3 py-2 text-left text-xs font-medium tracking-wide uppercase"
					>
						Time
					</th>
					{#each resources as resource (resource)}
						<th scope="col" class="text-muted-foreground min-w-28 border-l px-2 py-2 text-center text-xs font-semibold">
							<span class="flex items-center justify-center gap-1.5">
								<CircleDotIcon class="size-3.5 shrink-0" />
								<span class="truncate">{resource}</span>
							</span>
						</th>
					{/each}
				</tr>
			</thead>
			<tbody>
				{#each times as time (time.key)}
					<tr class="border-b last:border-b-0">
						<th scope="row" class="bg-background sticky left-0 z-10 w-20 min-w-20 px-3 py-3 text-left text-sm font-semibold tabular-nums">
							{time.label}
						</th>
						{#each resources as resource (resource)}
							{const slot = $derived(slotMap.get(`${resource}|${time.key}`))}
							<td class="border-l p-1.5 align-middle">
								{#if slot}
									{const available = $derived(availableCount(slot))}
									{const selected = $derived(selectedSlotId === slot.id)}
									<button
										type="button"
										class={cellClasses(slot, available, selected)}
										aria-pressed={selected}
										aria-label={`${resource} at ${time.label}, ${statusText(slot, available)}`}
										onclick={() => onSelect(slot.id)}
									>
										<span class="text-sm leading-tight font-semibold">{cellPrimary(slot, available)}</span>
										<span class="text-[0.65rem] leading-tight tracking-wide uppercase opacity-80">{cellSecondary(slot, available)}</span>
									</button>
								{:else}
									<div class="text-muted-foreground/40 flex min-w-28 items-center justify-center rounded-lg px-2 py-2 text-center text-xs">—</div>
								{/if}
							</td>
						{/each}
					</tr>
				{/each}
			</tbody>
		</table>
	</div>

	<div class="text-muted-foreground flex flex-wrap items-center gap-x-4 gap-y-1 text-xs" aria-label="Availability legend">
		<span class="flex items-center gap-1.5"><span class="size-2.5 rounded-full bg-emerald-500"></span>Available</span>
		<span class="flex items-center gap-1.5"><span class="bg-destructive size-2.5 rounded-full"></span>Full</span>
		<span class="flex items-center gap-1.5"><span class="bg-muted-foreground/40 size-2.5 rounded-full"></span>Unavailable</span>
		<span class="text-muted-foreground/80 ml-auto hidden sm:inline">{admin ? "Tap a slot" : "Tap a tee time"} to view details</span>
	</div>
</div>

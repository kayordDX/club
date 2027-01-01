<script lang="ts">
	import { Button, ButtonGroup, Popover } from "@kayord/ui";
	import { Calendar } from "@kayord/ui/calendar";
	import { CalendarIcon, ChevronLeftIcon, ChevronRightIcon } from "@lucide/svelte";
	import type { CalendarDate, DateValue } from "@internationalized/date";
	import { facilityToday, formatFacilityDate } from "#lib/booking/date.js";

	type Props = {
		value: CalendarDate;
		onChange: (..._args: [string]) => void;
	};

	let { value, onChange }: Props = $props();
	let datePickerOpen = $state(false);
	const today = facilityToday();
	const isToday = $derived(value.compare(today) === 0);
</script>

<div class="flex flex-wrap items-center gap-2">
	<div class="hidden flex-col sm:flex">
		<div class="font-bold">Select Date</div>
		<div class="text-muted-foreground text-xs">Pick a day</div>
	</div>
	<ButtonGroup.Root>
		<Button size="icon" variant="outline" class="size-11" aria-label="Previous day" onclick={() => onChange(value.add({ days: -1 }).toString())}>
			<ChevronLeftIcon />
		</Button>
		<Popover.Root bind:open={datePickerOpen}>
			<Popover.Trigger>
				{#snippet child({ props })}
					<Button variant="outline" class="min-h-11 justify-start text-start font-normal sm:w-70" aria-label="Select date" {...props}>
						<CalendarIcon class="me-2 size-4" />
						{formatFacilityDate(value)}
					</Button>
				{/snippet}
			</Popover.Trigger>
			<Popover.Content class="w-auto p-0">
				<Calendar
					{value}
					onValueChange={(next: DateValue | undefined) => {
						if (!next) return;
						onChange(next.toString());
						datePickerOpen = false;
					}}
					type="single"
					initialFocus
					captionLayout="dropdown"
				/>
			</Popover.Content>
		</Popover.Root>
		<Button size="icon" variant="outline" class="size-11" aria-label="Next day" onclick={() => onChange(value.add({ days: 1 }).toString())}>
			<ChevronRightIcon />
		</Button>
	</ButtonGroup.Root>
	<Button variant="outline" class="min-h-11" disabled={isToday} onclick={() => onChange(today.toString())}>Today</Button>
</div>

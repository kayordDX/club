<script lang="ts">
	import { Calendar } from "@kayord/ui/calendar";
	import { Button, Input, Label, Popover } from "@kayord/ui";
	import { CalendarIcon } from "@lucide/svelte";
	import type { DateValue } from "@internationalized/date";
	import { formatFacilityDate, parseFacilityDate } from "#lib/booking/date.js";

	type Props = {
		id: string;
		label: string;
		value?: string;
		placeholder?: string;
		onchange: (_value: string) => void;
	};

	let { id, label, value = "", placeholder = "Any date", onchange }: Props = $props();
	let open = $state(false);
	const selected = $derived(parseFacilityDate(value));
	const display = $derived(selected ? formatFacilityDate(selected) : placeholder);
</script>

<div class="space-y-1">
	<Label for={id}>{label}</Label>
	<div class="relative">
		<Input {id} value={display} readonly class="h-11 pr-12" aria-label={label} />
		<Popover.Root bind:open>
			<Popover.Trigger>
				{#snippet child({ props })}
					<Button
						{...props}
						type="button"
						variant="ghost"
						size="icon"
						class="absolute end-0 top-1/2 size-11 -translate-y-1/2"
						aria-label={`Choose ${label.toLowerCase()}`}
					>
						<CalendarIcon class="size-4" />
					</Button>
				{/snippet}
			</Popover.Trigger>
			<Popover.Content class="w-auto overflow-hidden p-0" align="start">
				<Calendar
					type="single"
					value={selected}
					onValueChange={(next: DateValue | undefined) => {
						if (!next) return;
						onchange(next.toString());
						open = false;
					}}
					initialFocus
					captionLayout="dropdown"
				/>
				{#if value}
					<div class="border-t p-2">
						<Button
							type="button"
							variant="ghost"
							size="sm"
							class="min-h-11 w-full"
							onclick={() => {
								onchange("");
								open = false;
							}}
						>
							Clear date
						</Button>
					</div>
				{/if}
			</Popover.Content>
		</Popover.Root>
	</div>
</div>

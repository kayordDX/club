<script lang="ts">
	import { Button, Card, Input, StatusDot } from "@kayord/ui";
	import { type SlotGetAllResponse } from "#lib/api/index.js";
	import { slotGetContracts } from "#lib/api/remote/slot.remote.js";
	import { formatCurrency, formatTime } from "#lib/booking/format.js";
	import { ChevronRightIcon, CircleDotIcon, ClockIcon, MinusIcon, PlusIcon } from "@lucide/svelte";

	type Props = {
		slot: SlotGetAllResponse;
		selectedDate: string;
		onBook: (..._args: [string, number, string]) => void;
	};

	let { slot, selectedDate, onBook }: Props = $props();

	let slotCount = $state(1);
	const available = $derived(Math.max(0, slot.total - slot.booked));
	const isUnavailable = $derived(available <= 0 || !slot.isEnabled || !slot.isAvailable);
</script>

<Card.Root class={["w-full min-w-0 gap-0 p-0", isUnavailable && "opacity-60"]} aria-disabled={isUnavailable}>
	<Card.Header class="bg-muted/40 border-b p-4">
		<div class="flex flex-wrap items-center justify-between gap-2">
			<div class="flex items-center gap-1">
				<ClockIcon class="text-muted-foreground size-4" />
				<div class="text-base font-semibold tabular-nums">
					{formatTime(slot.startDatetime)}
					<span class="text-muted-foreground">-</span>
					{formatTime(slot.endDatetime)}
				</div>
			</div>
			<div class="bg-background flex items-center gap-1.5 rounded-md border px-2 py-1 text-xs">
				<CircleDotIcon class="text-muted-foreground size-4" />
				<div class="font-bold">
					{slot.resourceName}
				</div>
			</div>
		</div>
	</Card.Header>
	<Card.Content class="flex flex-wrap items-end justify-between gap-4 p-4">
		<div class="flex w-full items-center justify-between gap-2">
			<p class="text-muted-foreground text-xs">
				{slot.total === 1
					? isUnavailable
						? "Unavailable"
						: "Available"
					: !slot.isEnabled
						? "Tee time unavailable"
						: available === 0
							? "Fully booked"
							: !slot.isAvailable
								? "Tee time unavailable"
								: `${available} of ${slot.total} places available`}
			</p>
			{#if slot.total > 1}
				<div class="flex flex-wrap items-center gap-1" aria-hidden="true">
					{#each Array(available), i (i)}
						<StatusDot.Root variant="success" />
					{/each}
					{#each Array(slot.booked), i (i)}
						<StatusDot.Root variant="error" />
					{/each}
				</div>
			{/if}
		</div>

		{#if slot.playerNames?.length}
			<div class="w-full text-sm">
				<p class="text-muted-foreground text-xs">Booked golfers</p>
				<p>{slot.playerNames.join(", ")}</p>
			</div>
		{/if}

		{#if slot.total > 1}
			<div class="flex flex-col gap-1">
				<div class="text-muted-foreground text-xs">Golfers</div>
				<div class="flex items-center gap-1">
					<Button
						size="icon"
						variant="outline"
						class="size-11"
						aria-label="Fewer golfers"
						onclick={() => slotCount--}
						disabled={isUnavailable || slotCount <= 1}
					>
						<MinusIcon class="size-4" />
					</Button>
					<Input
						type="number"
						min={1}
						max={available}
						aria-label="Number of golfers"
						disabled={isUnavailable}
						class="h-11 w-14 p-0 text-center"
						bind:value={slotCount}
					/>
					<Button
						size="icon"
						variant="outline"
						class="size-11"
						aria-label="More golfers"
						onclick={() => slotCount++}
						disabled={isUnavailable || slotCount >= available}
					>
						<PlusIcon class="size-4" />
					</Button>
				</div>
			</div>
		{/if}
		<div class="ml-auto flex flex-col items-end gap-3">
			<div class="w-full text-right">
				<div class="text-muted-foreground text-xs">Rates</div>
				<svelte:boundary>
					{#snippet failed()}<p class="text-sm">Unable to load rates</p>{/snippet}
					{#snippet pending()}<p class="text-muted-foreground text-sm">Loading rates…</p>{/snippet}
					{const contracts = $derived(await slotGetContracts(slot.id))}
					{#if contracts.length}
						<ul class="text-sm">
							{#each contracts as contract (contract.id)}
								<li>
									{contract.contractName}{contract.description ? ` · ${contract.description}` : ""}:
									<span class="font-semibold">{formatCurrency(contract.price)}</span>
								</li>
							{/each}
						</ul>
					{:else}
						<p class="text-muted-foreground text-sm">No rates available</p>
					{/if}
				</svelte:boundary>
			</div>
			<Button
				class="min-h-11"
				onclick={() => onBook(slot.id, slotCount, selectedDate)}
				disabled={isUnavailable || !Number.isInteger(slotCount) || slotCount < 1 || slotCount > available}
			>
				<ChevronRightIcon /> Book
			</Button>
		</div>
	</Card.Content>
</Card.Root>

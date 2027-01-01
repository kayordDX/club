<script lang="ts">
	import { formatCurrency } from "#lib/booking/format.js";
	import type { SelectedExtra } from "#lib/booking/schema.js";
	import type { PlayerDraft } from "#lib/booking/players.js";

	type PriceItem = {
		index: number;
		name: string;
		rateLabel: string;
		price: number;
	};

	type Props = {
		players: PlayerDraft[];
		selectedExtras: SelectedExtra[];
		totalPrice: number;
		incompletePreview?: boolean;
		reviewStatus?: string;
		participantSingular?: string;
		participantPlural?: string;
		priceItems?: PriceItem[];
	};

	let {
		players,
		selectedExtras,
		totalPrice,
		incompletePreview = false,
		reviewStatus,
		participantSingular = "Player",
		participantPlural = "Players",
		priceItems = [],
	}: Props = $props();

	const participantLabel = (item: { name: string }, index: number) => item.name || `Unnamed ${participantSingular.toLowerCase()} ${index + 1}`;
</script>

<div class="bg-muted/30 space-y-3 rounded-2xl border p-4" aria-label="Booking review">
	<h2 class="text-lg font-semibold">Review before saving</h2>
	<dl class="grid gap-2 text-sm sm:grid-cols-2">
		{#if reviewStatus}<div>
				<dt class="text-muted-foreground">Status</dt>
				<dd class="font-medium">{reviewStatus}</dd>
			</div>{/if}
		<div>
			<dt class="text-muted-foreground">{participantPlural}</dt>
			<dd class="font-medium">{players.map((player, index) => participantLabel(player, index)).join(", ")}</dd>
		</div>
		{#if priceItems.length > 0}
			<div class="sm:col-span-2">
				<dt class="text-muted-foreground">Rates</dt>
				<dd>
					<ul class="space-y-1">
						{#each priceItems as item (item.index)}
							<li class="flex flex-wrap justify-between gap-2">
								<span>{participantLabel(item, item.index)} · {item.rateLabel}</span>
								<span class="font-medium">{formatCurrency(item.price)}</span>
							</li>
						{/each}
					</ul>
				</dd>
			</div>
		{/if}
		<div>
			<dt class="text-muted-foreground">Extras</dt>
			<dd class="font-medium">
				{#if selectedExtras.length}
					<ul class="space-y-1">
						{#each selectedExtras as extra (extra.id)}
							<li>{extra.amount} × {extra.name} ({formatCurrency(extra.price * extra.amount)})</li>
						{/each}
					</ul>
				{:else}
					None
				{/if}
			</dd>
		</div>
		<div>
			<dt class="text-muted-foreground">Total</dt>
			<dd class="font-medium">{incompletePreview ? "Awaiting corrections" : formatCurrency(totalPrice)}</dd>
		</div>
	</dl>
</div>

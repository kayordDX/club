<script lang="ts">
	import { formatCurrency } from "#lib/booking/format.js";
	import type { SelectedExtra } from "#lib/booking/schema.js";
	import type { PlayerDraft } from "#lib/booking/players.js";

	type Props = {
		players: PlayerDraft[];
		selectedExtras: SelectedExtra[];
		totalPrice: number;
		incompletePreview?: boolean;
		reviewStatus?: string;
	};

	let { players, selectedExtras, totalPrice, incompletePreview = false, reviewStatus }: Props = $props();
</script>

<div class="bg-muted/30 space-y-3 rounded-2xl border p-4" aria-label="Booking review">
	<h2 class="text-lg font-semibold">Review before saving</h2>
	<dl class="grid gap-2 text-sm sm:grid-cols-2">
		{#if reviewStatus}<div>
				<dt class="text-muted-foreground">Status</dt>
				<dd class="font-medium">{reviewStatus}</dd>
			</div>{/if}
		<div>
			<dt class="text-muted-foreground">Players</dt>
			<dd class="font-medium">{players.map((player) => player.name || "Unnamed player").join(", ")}</dd>
		</div>
		<div>
			<dt class="text-muted-foreground">Extras</dt>
			<dd class="font-medium">{selectedExtras.length ? selectedExtras.map((extra) => `${extra.amount} × ${extra.name}`).join(", ") : "None"}</dd>
		</div>
		<div>
			<dt class="text-muted-foreground">Total</dt>
			<dd class="font-medium">{incompletePreview ? "Awaiting corrections" : formatCurrency(totalPrice)}</dd>
		</div>
	</dl>
</div>

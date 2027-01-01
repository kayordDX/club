<script lang="ts">
	import { Button, Input } from "@kayord/ui";
	import { MinusIcon, PlusIcon } from "@lucide/svelte";
	import type { SelectedExtra } from "#lib/booking/schema.js";

	type Props = {
		selectedExtras: Array<SelectedExtra>;
		index: number;
		label?: string;
	};

	let { selectedExtras = $bindable(), index, label }: Props = $props();
</script>

<Button
	size="icon"
	variant="outline"
	class="size-11"
	aria-label={`Decrease${label ? ` ${label}` : ""} amount`}
	onclick={() => selectedExtras[index].amount--}
	disabled={selectedExtras[index].amount <= 1}
>
	<MinusIcon class="size-4" />
</Button>
<Input
	class="h-11 w-14 p-0 text-center"
	type="number"
	inputmode="numeric"
	min={1}
	aria-label={label ? `${label} amount` : "Extra amount"}
	bind:value={selectedExtras[index].amount}
/>
<Button size="icon" variant="outline" class="size-11" aria-label={`Increase${label ? ` ${label}` : ""} amount`} onclick={() => selectedExtras[index].amount++}>
	<PlusIcon class="size-4" />
</Button>

<script lang="ts">
	import type { SlotSearchPlayerResponse } from "#lib/api/index.js";
	import { slotSearchPlayer } from "#lib/api/remote/slot.remote.js";
	import { Alert, Button, Input, Label } from "@kayord/ui";
	import { SearchIcon } from "@lucide/svelte";

	type Props = {
		slotId: string;
		existingUserIds?: string[];
		participantSingular?: string;
		onselect: (_player: SlotSearchPlayerResponse) => void;
		onmanual: () => void;
		oncancel: () => void;
	};

	let { slotId, existingUserIds = [], participantSingular = "Player", onselect, onmanual, oncancel }: Props = $props();

	const participantLower = $derived(participantSingular.toLowerCase());
	let searchInput = $state("");
	let isSearching = $state(false);
	let hasSearched = $state(false);
	let result = $state.raw<SlotSearchPlayerResponse | null>(null);
	let error = $state("");

	const displayName = $derived(
		result ? [result.firstName, result.lastName].filter(Boolean).join(" ") || result.email || result.phoneNumber || `Registered ${participantLower}` : ""
	);
	const displayContact = $derived(result ? (result.email ?? result.phoneNumber ?? "") : "");
	const alreadyAdded = $derived(Boolean(result && existingUserIds.includes(result.userId)));

	async function runSearch() {
		const query = searchInput.trim();
		if (query.length < 3) {
			error = "Enter an email address or cellphone number (at least 3 characters).";
			return;
		}
		isSearching = true;
		hasSearched = false;
		result = null;
		error = "";
		try {
			const found = await slotSearchPlayer({ slotId, params: { query } });
			result = found ?? null;
			hasSearched = true;
		} catch (cause) {
			error = cause instanceof Error ? cause.message : `Unable to search ${participantLower}s. Please try again.`;
		} finally {
			isSearching = false;
		}
	}
</script>

<div class="space-y-3" role="search" aria-label={`${participantSingular} search`}>
	<p class="text-muted-foreground text-sm">Search for a registered {participantLower} by their email address or cellphone number.</p>
	<div class="flex flex-wrap items-end gap-2">
		<div class="relative min-w-56 grow">
			<Label for="player-search-input" class="mb-1">Search {participantLower}</Label>
			<SearchIcon class="text-muted-foreground absolute top-1/2 left-3 size-4 -translate-y-1/2" />
			<Input
				id="player-search-input"
				bind:value={searchInput}
				type="search"
				inputmode="search"
				autocomplete="off"
				placeholder="Email or cellphone"
				aria-label={`Search ${participantLower}`}
				class="h-11 pl-9"
				disabled={isSearching}
				onkeydown={(event) => {
					if (event.key === "Enter") {
						event.preventDefault();
						void runSearch();
					}
				}}
			/>
		</div>
		<Button type="button" class="min-h-11" onclick={() => void runSearch()} disabled={isSearching || searchInput.trim().length < 3}>
			{isSearching ? "Searching..." : "Search"}
		</Button>
		<Button type="button" variant="outline" class="min-h-11" onclick={oncancel}>Cancel</Button>
	</div>

	{#if error}
		<Alert.Root variant="destructive">
			<Alert.Title>{participantSingular} search failed</Alert.Title>
			<Alert.Description>{error}</Alert.Description>
		</Alert.Root>
	{:else if isSearching}
		<p class="text-muted-foreground text-sm">Searching registered {participantLower}s…</p>
	{:else if hasSearched && !result}
		<p class="text-muted-foreground text-sm">No registered {participantLower} found. Check the email or cellphone, or enter their details manually.</p>
	{:else if result}
		<Button
			type="button"
			variant="outline"
			class="flex h-auto min-h-11 w-full items-center justify-between p-3 text-left"
			disabled={alreadyAdded}
			aria-label={alreadyAdded ? `Add ${displayName} (already added)` : `Add ${displayName}`}
			onclick={() => result && onselect(result)}
		>
			<span class="flex flex-col">
				<span class="font-medium">{displayName}</span>
				<span class="text-muted-foreground text-sm">{displayContact}</span>
				{#if result.contracts.length > 0}
					<span class="text-muted-foreground text-xs">{result.contracts.map((contract) => contract.contractName).join(", ")}</span>
				{/if}
			</span>
			<span class="text-sm">{alreadyAdded ? "Already added" : "Add to booking"}</span>
		</Button>
	{/if}

	<Button type="button" variant="ghost" size="sm" class="min-h-11" onclick={onmanual}>Enter details manually</Button>
</div>

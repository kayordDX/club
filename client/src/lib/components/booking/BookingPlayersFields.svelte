<script lang="ts">
	import { untrack, type Component } from "svelte";
	import { isEmptyPlayer } from "#lib/booking/players.js";
	import type { BookingFormState } from "./booking-form-state.svelte.js";
	import PlayerSearch from "./PlayerSearch.svelte";
	import { Badge, Button, Card } from "@kayord/ui";
	import { PlusIcon, SearchIcon, Trash2Icon, UserRoundIcon } from "@lucide/svelte";

	// The field components are created by `createAppForm` and accept the shared field props.
	type FieldComponents = { Select: Component<any>; Input: Component<any> };

	type Props = {
		state: BookingFormState;
		showProfileShortcut?: boolean;
		selfLabel?: string;
		disabled?: boolean;
		contractLabel?: string;
		slotTotal?: number;
	};

	let { state, showProfileShortcut = true, selfLabel = "Book for myself", disabled = false, contractLabel = "Contract", slotTotal }: Props = $props();

	const form = untrack(() => state.form);
	const players = untrack(() => state.players);
	const playerCount = $derived(players.current?.length ?? 0);
</script>

<div class="space-y-4">
	<div class="flex flex-wrap items-center justify-between gap-4">
		<div>
			<h2 class="text-lg font-semibold">Players</h2>
			<p class="text-muted-foreground text-sm">Manage the contact details for each player included in this booking.</p>
		</div>
		<div class="flex flex-wrap items-center gap-2">
			{#if state.remainingSlots !== undefined}
				<span class="text-muted-foreground text-sm">{state.remainingSlots} of {slotTotal} place(s) remaining</span>
			{/if}
			<Badge variant="outline">{playerCount} players</Badge>
			<Button
				variant="outline"
				size="sm"
				onclick={state.addPlayer}
				disabled={disabled || (state.enforceCapacity && state.remainingSlots !== undefined && playerCount >= state.remainingSlots)}
			>
				<PlusIcon class="size-4" />
				Add player
			</Button>
		</div>
	</div>

	<div class="space-y-4">
		<form.Field name="players">
			{#snippet children(field)}
				<div class="flex flex-col gap-4">
					{#each field.state.value as player, index (index)}
						<Card.Root>
							<Card.Header class="pb-4">
								<div class="flex items-center justify-between gap-4">
									<Card.Title class="text-base">{player.name || `Player ${index + 1}`}</Card.Title>
									<div class="flex items-center gap-2">
										{#if showProfileShortcut && !isEmptyPlayer(player)}
											<Button
												variant="outline"
												size="sm"
												class="h-6 px-2 text-xs"
												type="button"
												disabled={disabled || state.selfAlreadyAdded(index)}
												onclick={() => state.bookForSelf(index)}>Me</Button
											>
										{/if}
										<Button
											variant="ghost"
											size="sm"
											class="h-6 px-2 text-xs"
											type="button"
											onclick={() => state.removePlayer(index)}
											disabled={disabled || (field.state.value?.length ?? 0) <= 1}
											aria-label={`Remove player ${index + 1}`}
										>
											<Trash2Icon class="size-3" />
										</Button>
									</div>
								</div>
							</Card.Header>
							<Card.Content>
								{#if state.searchPlayerIndex === index}
									<PlayerSearch
										slotId={state.slotId}
										existingUserIds={state.otherPlayerUserIds(index)}
										onselect={(result) => state.selectSearchPlayer(index, result)}
										onmanual={() => state.openManualEntry(index)}
										oncancel={state.cancelPlayerSearch}
									/>
								{:else if isEmptyPlayer(player) && state.manualPlayerIndex !== index}
									<div class="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
										<p class="text-muted-foreground text-sm">Choose who this slot is for.</p>
										<div class="flex flex-wrap gap-2">
											{#if showProfileShortcut}
												<Button
													type="button"
													variant="outline"
													size="sm"
													disabled={disabled || state.selfAlreadyAdded(index)}
													onclick={() => state.bookForSelf(index)}
												>
													<UserRoundIcon class="size-4" />
													{selfLabel}
												</Button>
											{/if}
											<Button type="button" size="sm" {disabled} onclick={() => state.openPlayerSearch(index)}>
												<SearchIcon class="size-4" />
												Book for someone else
											</Button>
										</div>
									</div>
								{:else}
									<div class="grid gap-4 md:grid-cols-2">
										<form.AppField name={`players[${index}].contractId`}>
											{#snippet children(field: FieldComponents)}
												<field.Select label={contractLabel} items={state.contractItems(index)} disabled={state.optionsLoading || disabled} />
											{/snippet}
										</form.AppField>
										<form.AppField name={`players[${index}].name`}>
											{#snippet children(field: FieldComponents)}
												<field.Input label="Name" placeholder="Player full name" />
											{/snippet}
										</form.AppField>
										<form.AppField name={`players[${index}].cellNo`}>
											{#snippet children(field: FieldComponents)}
												<field.Input label={state.optionalContactDetails ? "Cell No (optional)" : "Cell No"} placeholder="e.g. 082 123 4567" />
											{/snippet}
										</form.AppField>
										<form.AppField name={`players[${index}].email`}>
											{#snippet children(field: FieldComponents)}
												<field.Input label={state.optionalContactDetails ? "Email (optional)" : "Email"} type="email" placeholder="player@email.com" />
											{/snippet}
										</form.AppField>
									</div>
								{/if}
							</Card.Content>
						</Card.Root>
					{/each}
				</div>
			{/snippet}
		</form.Field>
	</div>
</div>

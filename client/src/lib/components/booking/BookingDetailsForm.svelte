<script lang="ts">
	import type { ResolvedPathname } from "$app/types";
	import { untrack, type Snippet } from "svelte";

	import type { SlotSearchPlayerResponse } from "#lib/api/index.js";
	import { slotGetAll, slotGetContracts } from "#lib/api/remote/slot.remote.js";
	import { useUser } from "#lib/auth.js";
	import { applyFirstPlayerContract, applySearchResultToPlayer, applySelfToPlayer, isEmptyPlayer, type PlayerDraft } from "#lib/booking/players.js";
	import { formatCurrency, formatTime } from "#lib/booking/format.js";
	import { getSelectedExtrasTotal } from "#lib/booking/pricing.js";
	import { getPlayersSchema, type BookingExtraOption, type Players, type BookingFormSubmitHandler, type SelectedExtra } from "#lib/booking/schema.js";
	import { createAppForm, Form } from "#lib/components/Form/index.js";
	import Extras from "#lib/components/booking/Extras.svelte";
	import PlayerSearch from "#lib/components/booking/PlayerSearch.svelte";
	import { Alert, Badge, Button, Card } from "@kayord/ui";
	import { CalendarDaysIcon, ChevronLeftIcon, Clock3Icon, CreditCardIcon, PlusIcon, SearchIcon, Trash2Icon, UserRoundIcon } from "@lucide/svelte";

	type Props = {
		/** Card + form copy. */
		title: string;
		description: string;
		submitLabel: string;
		/** Optional pending label, shown while submitting. Defaults to "Saving...". */
		submittingLabel?: string;
		isSubmitting: boolean;
		backHref: ResolvedPathname;
		backLabel: string;
		onCancel?: () => void;
		showProfileShortcut?: boolean;
		selfLabel?: string;
		optionalContactDetails?: boolean;
		profileShortcutUser?: { name?: string | null; email?: string | null; phone_number?: string | null } | null;
		/** Account id linked when using the profile shortcut (admin bookings use the owner id). */
		profileShortcutUserId?: string;
		/** Optional header content, e.g. a countdown timer. */
		headerExtra?: Snippet;
		/** Optional header content aligned to the right, e.g. a status badge. */
		statusExtra?: Snippet;
		/** Slot being booked/edited. */
		slotId: string;
		facilityId: number;
		/** Date (YYYY-MM-DD) used for the slot availability query. */
		date: string;
		/** Human readable date shown in the summary. */
		dateLabel: string;
		/** Datetime values shown in the summary until the slot query resolves. */
		slotStartDatetime?: string | null;
		slotEndDatetime?: string | null;
		/** Initial player drafts. */
		initialPlayers: PlayerDraft[];
		/** Initial selected extras. */
		initialExtras: SelectedExtra[];
		/** Already-authorized contracts for the booking owner (admin creation/edit). */
		availableContracts?: Array<{ id: number; contractName: string; description?: string | null; price: number }>;
		/** Already-authorized extras for this booking owner and slot. */
		availableExtras?: BookingExtraOption[];
		/** Legacy contracts are only offered to players that already held them. */
		preservedContracts?: Array<{ id: number; contractName: string; description?: string | null; price: number }>;
		/** Admin adapters supply capacity without querying customer-authorized endpoints. */
		slotAvailability?: { total: number; booked: number; startDatetime: string; endDatetime?: string | null };
		authorizedAvailability?: boolean;
		optionsLoading?: boolean;
		enforceCapacity?: boolean;
		/** Optional status included in the pre-save review. */
		reviewStatus?: string;
		/**
		 * Players on this slot that already belong to the current booking. They are
		 * added back to the slot's booked count so the capacity calculation is
		 * correct when editing. Defaults to 0 (create flow).
		 */
		ownPlayerCount?: number;
		/** Called with the finalised players + extras on submit. */
		onSubmit: BookingFormSubmitHandler;
	};

	let {
		title,
		description,
		submitLabel,
		submittingLabel = "Saving...",
		isSubmitting,
		backHref,
		backLabel,
		onCancel,
		showProfileShortcut = true,
		selfLabel = "Book for myself",
		optionalContactDetails = false,
		profileShortcutUser,
		profileShortcutUserId,
		headerExtra,
		statusExtra,
		slotId,
		facilityId,
		date,
		dateLabel,
		slotStartDatetime,
		slotEndDatetime,
		initialPlayers,
		initialExtras,
		availableContracts,
		availableExtras,
		preservedContracts = [],
		slotAvailability,
		authorizedAvailability = false,
		optionsLoading = false,
		enforceCapacity = true,
		reviewStatus,
		ownPlayerCount = 0,
		onSubmit,
	}: Props = $props();

	const user = useUser();

	const customerContracts = untrack(() => availableContracts) === undefined ? await slotGetContracts(untrack(() => slotId)) : [];
	const contracts = $derived(availableContracts ?? customerContracts);
	const customerSlots = untrack(() => authorizedAvailability) ? [] : await slotGetAll(untrack(() => ({ facilityId, date: new Date(date).toISOString() })));
	const slot = $derived(authorizedAvailability ? slotAvailability : customerSlots.find((item) => item.id === slotId));
	const remainingSlots = $derived(slot ? slot.total - slot.booked + ownPlayerCount : undefined);
	const summaryStart = $derived(slot?.startDatetime ?? slotStartDatetime);
	const summaryEnd = $derived(slot?.endDatetime ?? slotEndDatetime);
	const selfUserId = $derived(profileShortcutUserId ?? user?.sub ?? "");
	let searchedContracts = $state<Record<string, Array<{ id: number; contractName: string; description?: string | null; price: number }>>>({});
	let searchPlayerIndex = $state<number | null>(null);
	let manualPlayerIndex = $state<number | null>(null);

	function searchedContractKey(playerId: string) {
		return `${slotId}:${playerId}`;
	}

	function contractsForPlayer(player?: PlayerDraft | null) {
		const searched = player?.userId ? searchedContracts[searchedContractKey(player.userId)] : undefined;
		return searched ?? contracts;
	}

	function playerContracts(index: number) {
		const player = players.current?.[index];
		const available = contractsForPlayer(player);
		const selected = player?.contractId ?? "";
		const preserved = preservedContracts.find((contract) => String(contract.id) === selected);
		return preserved && !available.some((contract) => contract.id === preserved.id) ? [...available, preserved] : available;
	}

	function otherPlayerUserIds(index: number) {
		return (players.current ?? []).flatMap((player, playerIndex) => (playerIndex !== index && player.userId ? [player.userId] : []));
	}

	function selfAlreadyAdded(index: number) {
		return Boolean(selfUserId) && otherPlayerUserIds(index).includes(selfUserId);
	}

	function contractItems(index: number) {
		return playerContracts(index).map((contract) => ({
			value: String(contract.id),
			label: `${contract.contractName}${contract.description ? ` ${contract.description}` : ""} - R ${contract.price.toFixed(2)}`,
		}));
	}

	let selectedExtras: Array<SelectedExtra> = $state(untrack(() => initialExtras));

	const form = createAppForm(() => ({
		defaultValues: {
			players: initialPlayers,
		} satisfies Players,
		validators: {
			onChange: getPlayersSchema(optionalContactDetails),
		},
		onSubmit: async ({ value }) => {
			if (optionsLoading || incompatiblePlayers.length || incompatibleExtras.length || overCapacity) return;
			await onSubmit({ players: value.players, extras: pricedExtras });
		},
	}));

	const players = form.useStore((state) => state.values.players);
	const playerCount = $derived(players.current?.length ?? 0);

	const addPlayer = () => {
		const firstContractId = players.current?.[0]?.contractId ?? "";
		const eligible = contracts.some((contract) => String(contract.id) === firstContractId);
		form.setFieldValue("players", (prev) => [...prev, { name: "", cellNo: "", email: "", contractId: eligible ? firstContractId : "" }]);
	};

	const removePlayer = (index: number) => {
		searchPlayerIndex = null;
		manualPlayerIndex = null;
		form.setFieldValue("players", (prev) => prev.filter((_, i) => i !== index));
	};

	const bookForSelf = (index: number) => {
		if (selfAlreadyAdded(index)) return;
		searchPlayerIndex = null;
		manualPlayerIndex = null;
		const profile = profileShortcutUser ?? user;
		const options = contracts;
		form.setFieldValue(`players[${index}]`, (current) => {
			const next = applySelfToPlayer(current, profile, selfUserId);
			return { ...next, contractId: next.contractId || (options[0] ? String(options[0].id) : "") };
		});
	};

	const selectSearchPlayer = (index: number, result: SlotSearchPlayerResponse) => {
		if ((players.current ?? []).some((player, playerIndex) => playerIndex !== index && player.userId === result.userId)) return;
		searchedContracts = { ...searchedContracts, [searchedContractKey(result.userId)]: result.contracts };
		searchPlayerIndex = null;
		manualPlayerIndex = null;
		form.setFieldValue(`players[${index}]`, (current) => applySearchResultToPlayer(current, result));
	};

	const openPlayerSearch = (index: number) => {
		manualPlayerIndex = null;
		searchPlayerIndex = index;
	};

	const openManualEntry = (index: number) => {
		searchPlayerIndex = null;
		manualPlayerIndex = index;
	};

	// When the first player picks a contract, fill in any other players that don't
	// have a contract yet. Players that already have a contract are never overridden.
	let lastFirstContractId = $state("");
	$effect(() => {
		const firstContractId = players.current?.[0]?.contractId ?? "";
		if (firstContractId && firstContractId !== lastFirstContractId && contracts.some((contract) => String(contract.id) === firstContractId)) {
			lastFirstContractId = firstContractId;
			form.setFieldValue("players", (prev) => applyFirstPlayerContract(prev));
		}
	});

	const incompatiblePlayers = $derived(
		(players.current ?? []).flatMap((player, index) =>
			player.contractId && !playerContracts(index).some((contract) => String(contract.id) === player.contractId) ? [index + 1] : []
		)
	);
	const incompatibleExtras = $derived(availableExtras ? selectedExtras.filter((extra) => !availableExtras.some((option) => option.id === extra.id)) : []);
	const pricedExtras = $derived(
		selectedExtras.map((extra) => ({ ...extra, price: availableExtras?.find((option) => option.id === extra.id)?.price ?? extra.price }))
	);
	const overCapacity = $derived(enforceCapacity && remainingSlots !== undefined && playerCount > remainingSlots);
	const incompletePreview = $derived(optionsLoading || incompatiblePlayers.length > 0 || incompatibleExtras.length > 0);
	const totalPrice = $derived(
		(players.current ?? [])
			.map((player, index) => playerContracts(index).find((contract) => contract.id === Number(player.contractId))?.price ?? 0)
			.reduce((sum, price) => sum + price, 0) + getSelectedExtrasTotal(pricedExtras)
	);
</script>

<Card.Root class="border-border/60 overflow-hidden border shadow-sm">
	<Card.Header class="border-border/60 border-b">
		<div class="flex flex-col gap-3 md:flex-row md:items-start md:justify-between">
			<div class="space-y-2">
				<Card.Title class="text-2xl">{title}</Card.Title>
				<Card.Description class="max-w-2xl text-sm leading-6">{description}</Card.Description>
				{@render headerExtra?.()}
			</div>
			{@render statusExtra?.()}
		</div>
	</Card.Header>

	<Form {form}>
		<fieldset disabled={isSubmitting} class="contents">
			<Card.Content class="space-y-6 p-6">
				{#if optionsLoading}<p role="status">Loading destination capacity, eligible contracts and prices. Your drafts are retained.</p>{/if}
				{#if !optionsLoading && (incompatiblePlayers.length || incompatibleExtras.length || overCapacity)}
					<Alert.Root variant="destructive">
						<Alert.Title>Correct selections before saving</Alert.Title>
						<Alert.Description>
							{#if incompatiblePlayers.length}Choose an eligible destination contract for player(s) {incompatiblePlayers.join(", ")}.
							{/if}
							{#if incompatibleExtras.length}Remove unavailable extras: {incompatibleExtras.map((extra) => extra.name).join(", ")}.
							{/if}
							{#if overCapacity}This slot has only {remainingSlots} place(s) available for this booking. Choose another slot or remove players.{/if}
						</Alert.Description>
					</Alert.Root>
				{/if}
				<div class="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
					<div class="rounded-2xl border p-4">
						<div class="text-muted-foreground flex items-center gap-2 text-xs tracking-[0.18em] uppercase">
							<CalendarDaysIcon class="size-4" />
							Date
						</div>
						<p class="mt-3 text-sm font-semibold">{dateLabel}</p>
					</div>
					<div class="rounded-2xl border p-4">
						<div class="text-muted-foreground flex items-center gap-2 text-xs tracking-[0.18em] uppercase">
							<Clock3Icon class="size-4" />
							Time
						</div>
						<p class="mt-3 text-sm font-semibold">{formatTime(summaryStart)} - {formatTime(summaryEnd)}</p>
					</div>
					<div class="rounded-2xl border p-4">
						<div class="text-muted-foreground flex items-center gap-2 text-xs tracking-[0.18em] uppercase">
							<UserRoundIcon class="size-4" />
							Players
						</div>
						<p class="mt-3 text-sm font-semibold">{playerCount} total</p>
					</div>
					<div class="rounded-2xl border p-4">
						<div class="text-muted-foreground flex items-center gap-2 text-xs tracking-[0.18em] uppercase">
							<CreditCardIcon class="size-4" />
							Total
						</div>
						<p class="mt-3 text-sm font-semibold">{incompletePreview ? "Awaiting corrections" : formatCurrency(totalPrice)}</p>
					</div>
				</div>

				<div class="space-y-4">
					<div class="flex flex-wrap items-center justify-between gap-4">
						<div>
							<h2 class="text-lg font-semibold">Players</h2>
							<p class="text-muted-foreground text-sm">Manage the contact details for each player included in this booking.</p>
						</div>
						<div class="flex flex-wrap items-center gap-2">
							{#if remainingSlots !== undefined}
								<span class="text-muted-foreground text-sm">{remainingSlots} of {slot?.total} slot(s) remaining</span>
							{/if}
							<Badge variant="outline">{playerCount} players</Badge>
							<Button
								variant="outline"
								size="sm"
								onclick={addPlayer}
								disabled={enforceCapacity && remainingSlots !== undefined && playerCount >= remainingSlots}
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
																disabled={selfAlreadyAdded(index)}
																onclick={() => bookForSelf(index)}>Me</Button
															>
														{/if}
														<Button
															variant="ghost"
															size="sm"
															class="h-6 px-2 text-xs"
															type="button"
															onclick={() => removePlayer(index)}
															disabled={(field.state.value?.length ?? 0) <= 1}
															aria-label={`Remove player ${index + 1}`}
														>
															<Trash2Icon class="size-3" />
														</Button>
													</div>
												</div>
											</Card.Header>
											<Card.Content>
												{#if searchPlayerIndex === index}
													<PlayerSearch
														{slotId}
														existingUserIds={otherPlayerUserIds(index)}
														onselect={(result) => selectSearchPlayer(index, result)}
														onmanual={() => openManualEntry(index)}
														oncancel={() => (searchPlayerIndex = null)}
													/>
												{:else if isEmptyPlayer(player) && manualPlayerIndex !== index}
													<div class="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
														<p class="text-muted-foreground text-sm">Choose who this slot is for.</p>
														<div class="flex flex-wrap gap-2">
															{#if showProfileShortcut}
																<Button type="button" variant="outline" size="sm" disabled={selfAlreadyAdded(index)} onclick={() => bookForSelf(index)}>
																	<UserRoundIcon class="size-4" />
																	{selfLabel}
																</Button>
															{/if}
															<Button type="button" size="sm" onclick={() => openPlayerSearch(index)}>
																<SearchIcon class="size-4" />
																Book for someone else
															</Button>
														</div>
													</div>
												{:else}
													<div class="grid gap-4 md:grid-cols-2">
														<form.AppField name={`players[${index}].contractId`}>
															{#snippet children(field)}
																<field.Select label="Contract" items={contractItems(index)} disabled={optionsLoading} />
															{/snippet}
														</form.AppField>
														<form.AppField name={`players[${index}].name`}>
															{#snippet children(field)}
																<field.Input label="Name" placeholder="Player full name" />
															{/snippet}
														</form.AppField>
														<form.AppField name={`players[${index}].cellNo`}>
															{#snippet children(field)}
																<field.Input label={optionalContactDetails ? "Cell No (optional)" : "Cell No"} placeholder="e.g. 082 123 4567" />
															{/snippet}
														</form.AppField>
														<form.AppField name={`players[${index}].email`}>
															{#snippet children(field)}
																<field.Input label={optionalContactDetails ? "Email (optional)" : "Email"} type="text" placeholder="player@email.com" />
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

				<div class="space-y-4">
					<div class="flex items-center justify-between gap-4">
						<div>
							<h2 class="text-lg font-semibold">Extras</h2>
							<p class="text-muted-foreground text-sm">Add or remove extras for this booking.</p>
						</div>
					</div>
					<Extras {facilityId} bind:selectedExtras {availableExtras} />
				</div>
				<div class="bg-muted/30 space-y-3 rounded-2xl border p-4" aria-label="Booking review">
					<h2 class="text-lg font-semibold">Review before saving</h2>
					<dl class="grid gap-2 text-sm sm:grid-cols-2">
						{#if reviewStatus}<div>
								<dt class="text-muted-foreground">Status</dt>
								<dd class="font-medium">{reviewStatus}</dd>
							</div>{/if}
						<div>
							<dt class="text-muted-foreground">Players</dt>
							<dd class="font-medium">{(players.current ?? []).map((player) => player.name || "Unnamed player").join(", ")}</dd>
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
			</Card.Content>
			<Card.Footer class="flex flex-wrap justify-between gap-3 border-t">
				{#if onCancel}
					<Button variant="outline" onclick={onCancel} disabled={isSubmitting}>Cancel</Button>
				{:else}
					<Button href={backHref} variant="ghost">
						<ChevronLeftIcon class="size-4" />
						{backLabel}
					</Button>
				{/if}
				<div class="flex items-center gap-3">
					<span class="text-muted-foreground text-sm">Total: {incompletePreview ? "Awaiting corrections" : formatCurrency(totalPrice)}</span>
					<Button type="submit" disabled={isSubmitting || incompletePreview || overCapacity}>{isSubmitting ? submittingLabel : submitLabel}</Button>
				</div>
			</Card.Footer>
		</fieldset>
	</Form>
</Card.Root>

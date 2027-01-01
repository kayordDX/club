<script lang="ts">
	import type { ResolvedPathname } from "$app/types";
	import { untrack, type Snippet } from "svelte";
	import type { SlotGetAllResponse } from "#lib/api/index.js";
	import { slotGetAll, slotGetContracts } from "#lib/api/remote/slot.remote.js";
	import { useUser } from "#lib/auth.js";
	import { applySelfToPlayer, type PlayerDraft } from "#lib/booking/players.js";
	import { facilityDateStringToApi } from "#lib/booking/date.js";
	import { formatCurrency, formatTime } from "#lib/booking/format.js";
	import type { BookingFormSubmitHandler, SelectedExtra } from "#lib/booking/schema.js";
	import { Form } from "#lib/components/Form/index.js";
	import { createBookingFormState, type ContractOption } from "./booking-form-state.svelte.js";
	import BookingPlayersFields from "./BookingPlayersFields.svelte";
	import BookingReview from "./BookingReview.svelte";
	import Extras from "./Extras.svelte";
	import { Alert, Button, Card } from "@kayord/ui";
	import { CalendarDaysIcon, ChevronLeftIcon, Clock3Icon, CreditCardIcon, UserRoundIcon } from "@lucide/svelte";

	type Props = {
		title: string;
		description: string;
		submitLabel: string;
		submittingLabel?: string;
		isSubmitting: boolean;
		backHref: ResolvedPathname;
		backLabel: string;
		onCancel?: () => void;
		headerExtra?: Snippet;
		statusExtra?: Snippet;
		submitError?: string;
		slotId: string;
		facilityId: number;
		date: string;
		dateLabel: string;
		slotStartDatetime?: string | null;
		slotEndDatetime?: string | null;
		initialPlayers: PlayerDraft[];
		initialExtras: SelectedExtra[];
		preservedContracts?: ContractOption[];
		ownPlayerCount?: number;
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
		headerExtra,
		statusExtra,
		submitError,
		slotId,
		facilityId,
		date,
		dateLabel,
		slotStartDatetime,
		slotEndDatetime,
		initialPlayers,
		initialExtras,
		preservedContracts = [],
		ownPlayerCount = 0,
		onSubmit,
	}: Props = $props();

	const user = useUser();
	const contracts = await slotGetContracts(untrack(() => slotId));
	const customerSlots = await slotGetAll(untrack(() => ({ facilityId, date: facilityDateStringToApi(date) ?? `${date}T00:00:00.000Z` })));
	const startingPlayers = untrack(() => initialPlayers).map((player, index) =>
		index === 0 && !player.name && !player.email && !player.cellNo && user ? applySelfToPlayer(player, user, user.sub) : player
	);
	const firstContractId = untrack(() => contracts[0]?.id);
	if (firstContractId) {
		startingPlayers[0] = {
			...startingPlayers[0],
			contractId: startingPlayers[0].contractId || String(firstContractId),
		};
	}
	const slot = $derived((customerSlots as SlotGetAllResponse[]).find((item) => item.id === slotId));
	const remainingSlots = $derived(slot ? slot.total - slot.booked + ownPlayerCount : undefined);
	const summaryStart = $derived(slot?.startDatetime ?? slotStartDatetime);
	const summaryEnd = $derived(slot?.endDatetime ?? slotEndDatetime);

	const state = createBookingFormState({
		slotId: () => slotId,
		initialPlayers: () => startingPlayers,
		initialExtras: () => initialExtras,
		contracts: () => contracts,
		preservedContracts: () => preservedContracts,
		optionalContactDetails: () => false,
		enforceCapacity: () => true,
		remainingSlots: () => remainingSlots,
		profileShortcutUser: () => user,
		profileShortcutUserId: () => user?.sub,
		user,
		onSubmit: untrack(() => onSubmit),
	});

	const form = state.form;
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
				{#if submitError}
					<Alert.Root variant="destructive">
						<Alert.Title>Booking not created</Alert.Title>
						<Alert.Description>{submitError}</Alert.Description>
					</Alert.Root>
				{/if}
				{#if state.overCapacity}
					<Alert.Root variant="destructive">
						<Alert.Title>Correct selections before saving</Alert.Title>
						<Alert.Description>
							This tee time has only {remainingSlots} place(s) available for this booking. Choose another tee time or remove golfers.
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
							Golfers
						</div>
						<p class="mt-3 text-sm font-semibold">{state.playerCount} {state.playerCount === 1 ? "golfer" : "golfers"}</p>
					</div>
					<div class="rounded-2xl border p-4">
						<div class="text-muted-foreground flex items-center gap-2 text-xs tracking-[0.18em] uppercase">
							<CreditCardIcon class="size-4" />
							Total
						</div>
						<p class="mt-3 text-sm font-semibold">{state.incompletePreview ? "Awaiting corrections" : formatCurrency(state.totalPrice)}</p>
					</div>
				</div>

				<BookingPlayersFields
					{state}
					slotTotal={slot?.total}
					disabled={isSubmitting}
					contractLabel="Rate / Option"
					participantSingular="Golfer"
					participantPlural="Golfers"
					slotTerm="tee time"
				/>

				<div class="space-y-4">
					<div>
						<h2 class="text-lg font-semibold">Extras</h2>
						<p class="text-muted-foreground text-sm">Add or remove extras for this booking.</p>
					</div>
					<Extras {facilityId} bind:selectedExtras={state.selectedExtras} />
				</div>

				<BookingReview
					players={state.players.current ?? []}
					selectedExtras={state.selectedExtras}
					totalPrice={state.totalPrice}
					incompletePreview={state.incompletePreview}
					participantSingular="Golfer"
					participantPlural="Golfers"
					priceItems={state.playerPriceItems}
				/>

				<p class="text-muted-foreground text-sm">
					Your places are held temporarily while payment is pending; the next screen shows the expiry countdown. Complete payment online with an available
					payment method, or redeem an eligible voucher, before the hold expires. Keep this page open until checkout completes.
				</p>
			</Card.Content>
			<Card.Footer class="flex flex-wrap justify-between gap-3 border-t">
				{#if onCancel}
					<Button variant="outline" class="min-h-11" onclick={onCancel} disabled={isSubmitting}>Cancel</Button>
				{:else}
					<Button href={backHref} variant="ghost" class="min-h-11">
						<ChevronLeftIcon class="size-4" />
						{backLabel}
					</Button>
				{/if}
				<div class="flex items-center gap-3">
					<span class="text-muted-foreground text-sm">Total: {state.incompletePreview ? "Awaiting corrections" : formatCurrency(state.totalPrice)}</span>
					<Button type="submit" class="min-h-11" disabled={isSubmitting || state.incompletePreview || state.overCapacity}>
						{isSubmitting ? submittingLabel : submitLabel}
					</Button>
				</div>
			</Card.Footer>
		</fieldset>
	</Form>
</Card.Root>

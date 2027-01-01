<script lang="ts">
	import type { ResolvedPathname } from "$app/types";
	import { untrack, type Snippet } from "svelte";
	import { useUser } from "#lib/auth.js";
	import { type PlayerDraft } from "#lib/booking/players.js";
	import { formatCurrency, formatTime } from "#lib/booking/format.js";
	import type { BookingExtraOption, BookingFormSubmitHandler, SelectedExtra } from "#lib/booking/schema.js";
	import { Form } from "#lib/components/Form/index.js";
	import { createBookingFormState, type ContractOption, type Profile } from "./booking-form-state.svelte.js";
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
		slotId: string;
		facilityId: number;
		dateLabel: string;
		slotStartDatetime?: string | null;
		slotEndDatetime?: string | null;
		initialPlayers: PlayerDraft[];
		initialExtras: SelectedExtra[];
		availableContracts: ContractOption[];
		availableExtras?: BookingExtraOption[];
		preservedContracts?: ContractOption[];
		slotAvailability?: { total: number; booked: number; startDatetime: string; endDatetime?: string | null };
		optionsLoading?: boolean;
		enforceCapacity?: boolean;
		ownPlayerCount?: number;
		reviewStatus?: string;
		showProfileShortcut?: boolean;
		selfLabel?: string;
		profileShortcutUser?: Profile | null;
		profileShortcutUserId?: string;
		optionalContactDetails?: boolean;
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
		slotId,
		facilityId,
		dateLabel,
		slotStartDatetime,
		slotEndDatetime,
		initialPlayers,
		initialExtras,
		availableContracts,
		availableExtras,
		preservedContracts = [],
		slotAvailability,
		optionsLoading = false,
		enforceCapacity = true,
		ownPlayerCount = 0,
		reviewStatus,
		showProfileShortcut = true,
		selfLabel = "Book for myself",
		profileShortcutUser = null,
		profileShortcutUserId,
		optionalContactDetails = false,
		onSubmit,
	}: Props = $props();

	const user = useUser();
	const startingPlayers = untrack(() => initialPlayers);
	const slot = $derived(slotAvailability);
	const remainingSlots = $derived(slot ? slot.total - slot.booked + ownPlayerCount : undefined);
	const summaryStart = $derived(slot?.startDatetime ?? slotStartDatetime);
	const summaryEnd = $derived(slot?.endDatetime ?? slotEndDatetime);

	const state = createBookingFormState({
		slotId: () => slotId,
		initialPlayers: () => startingPlayers,
		initialExtras: () => initialExtras,
		contracts: () => availableContracts,
		preservedContracts: () => preservedContracts,
		availableExtras: () => availableExtras,
		optionalContactDetails: () => optionalContactDetails,
		optionsLoading: () => optionsLoading,
		enforceCapacity: () => enforceCapacity,
		remainingSlots: () => remainingSlots,
		profileShortcutUser: () => profileShortcutUser ?? user,
		profileShortcutUserId: () => profileShortcutUserId ?? user?.sub,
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
				{#if state.optionsLoading}<p role="status">Loading destination capacity, eligible contracts and prices. Your drafts are retained.</p>{/if}
				{#if !state.optionsLoading && (state.incompatiblePlayers.length || state.incompatibleExtras.length || state.overCapacity)}
					<Alert.Root variant="destructive">
						<Alert.Title>Correct selections before saving</Alert.Title>
						<Alert.Description>
							{#if state.incompatiblePlayers.length}Choose an eligible destination contract for player(s) {state.incompatiblePlayers.join(", ")}.
							{/if}
							{#if state.incompatibleExtras.length}Remove unavailable extras: {state.incompatibleExtras.map((extra) => extra.name).join(", ")}.
							{/if}
							{#if state.overCapacity}This slot has only {remainingSlots} place(s) available for this booking. Choose another slot or remove players.{/if}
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
						<p class="mt-3 text-sm font-semibold">{state.playerCount} total</p>
					</div>
					<div class="rounded-2xl border p-4">
						<div class="text-muted-foreground flex items-center gap-2 text-xs tracking-[0.18em] uppercase">
							<CreditCardIcon class="size-4" />
							Total
						</div>
						<p class="mt-3 text-sm font-semibold">{state.incompletePreview ? "Awaiting corrections" : formatCurrency(state.totalPrice)}</p>
					</div>
				</div>

				<BookingPlayersFields {state} slotTotal={slot?.total} {showProfileShortcut} {selfLabel} disabled={isSubmitting} contractLabel="Contract" />

				<div class="space-y-4">
					<div>
						<h2 class="text-lg font-semibold">Extras</h2>
						<p class="text-muted-foreground text-sm">Add or remove extras for this booking.</p>
					</div>
					<Extras {facilityId} bind:selectedExtras={state.selectedExtras} {availableExtras} />
				</div>

				<BookingReview
					players={state.players.current ?? []}
					selectedExtras={state.selectedExtras}
					totalPrice={state.totalPrice}
					incompletePreview={state.incompletePreview}
					priceItems={state.playerPriceItems}
					{reviewStatus}
				/>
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
					<Button type="submit" class="min-h-11" disabled={isSubmitting || state.incompletePreview || state.overCapacity || state.optionsLoading}>
						{isSubmitting ? submittingLabel : submitLabel}
					</Button>
				</div>
			</Card.Footer>
		</fieldset>
	</Form>
</Card.Root>

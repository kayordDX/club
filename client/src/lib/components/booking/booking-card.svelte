<script lang="ts">
	import type { ResolvedPathname } from "$app/types";
	import type { BookingSummaryDTO } from "#lib/api/index.js";
	import { BookingStatusEnum } from "#lib/api/index.js";
	import { formatCurrency, formatDate, formatDay, formatMonthShort, formatTime } from "#lib/booking/format.js";
	import { getBookingPayUrl, getBookingRebookUrl } from "#lib/booking/payUrl.js";
	import { statusBadgeVariant, statusLabel } from "#lib/booking/status.js";
	import CountdownTimer from "#lib/components/CountdownTimer.svelte";
	import { getInitials } from "#lib/util.js";
	import { Avatar, Badge, Button, Card } from "@kayord/ui";
	import { CalendarDaysIcon, CircleDotIcon, Clock3Icon, MapPinIcon, PencilIcon, UserRoundIcon } from "@lucide/svelte";

	type Props = {
		booking: BookingSummaryDTO;
		detailHref: ResolvedPathname;
		editHref?: ResolvedPathname;
	};

	let { booking, detailHref, editHref }: Props = $props();

	const dateParts = $derived({
		day: formatDay(booking.slotStartDatetime),
		month: formatMonthShort(booking.slotStartDatetime),
	});

	const players = $derived((booking.playerNames ?? []).filter((name) => name.trim().length > 0));
	const visiblePlayers = $derived(players.slice(0, 4));
	const extraPlayers = $derived(Math.max(0, Math.max(booking.playerCount, players.length) - visiblePlayers.length));
	const clubName = $derived(booking.outletName ?? booking.facilityName ?? "Club booking");
	const hasOutstanding = $derived(booking.amountOutstanding > 0);
	const canEdit = $derived(booking.bookingStatusId === BookingStatusEnum.Pending && editHref !== undefined);
	const isPendingUnpaid = $derived(booking.bookingStatusId === BookingStatusEnum.Pending && !booking.isPaid && hasOutstanding);
	const isExpired = $derived(booking.bookingStatusId === BookingStatusEnum.Expired);
	const payHref = $derived(isPendingUnpaid ? getBookingPayUrl(booking.id, booking, booking.playerCount) : undefined);
	const rebookHref = $derived(isExpired ? getBookingRebookUrl(booking) : undefined);
</script>

<Card.Root class="overflow-hidden" data-testid={`booking-card-${booking.id}`}>
	<Card.Content class="p-4 sm:p-5">
		<div class="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
			<div class="flex min-w-0 items-start gap-4">
				<div class="bg-primary/10 text-primary flex w-16 shrink-0 flex-col items-center rounded-xl px-2 py-2.5 text-center">
					<span class="text-[0.65rem] font-semibold tracking-wide">{dateParts.month}</span>
					<span class="text-2xl leading-none font-bold">{dateParts.day}</span>
				</div>

				<div class="min-w-0 flex-1 space-y-2">
					<div class="flex flex-wrap items-center gap-2">
						<h3 class="truncate text-base font-semibold">{clubName}</h3>
						<Badge variant={statusBadgeVariant(booking.bookingStatusId)}>{statusLabel(booking.bookingStatusId)}</Badge>
					</div>

					<div class="text-muted-foreground flex flex-wrap items-center gap-x-3 gap-y-1 text-sm">
						<span class="flex items-center gap-1.5">
							<MapPinIcon class="size-3.5" />
							{booking.facilityName ?? "Facility TBD"}
						</span>
						<span class="flex items-center gap-1.5">
							<CircleDotIcon class="size-3.5" />
							{booking.resourceName ?? "Court TBD"}
						</span>
					</div>

					<div class="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm">
						<span class="flex items-center gap-1.5">
							<CalendarDaysIcon class="text-muted-foreground size-3.5" />
							{formatDate(booking.slotStartDatetime)}
						</span>
						<span class="flex items-center gap-1.5 font-medium tabular-nums">
							<Clock3Icon class="text-muted-foreground size-3.5" />
							{formatTime(booking.slotStartDatetime)} – {formatTime(booking.slotEndDatetime)}
						</span>
					</div>

					<div class="flex items-center gap-2 text-sm">
						{#if visiblePlayers.length > 0}
							<Avatar.Group class="shrink-0">
								{#each visiblePlayers as player, index (index)}
									<Avatar.Root size="sm">
										<Avatar.Fallback class="bg-primary/15 text-primary font-semibold">{getInitials(player)}</Avatar.Fallback>
									</Avatar.Root>
								{/each}
								{#if extraPlayers > 0}
									<Avatar.GroupCount>+{extraPlayers}</Avatar.GroupCount>
								{/if}
							</Avatar.Group>
							<span class="text-muted-foreground min-w-0 truncate">{players.join(", ")}</span>
						{:else}
							<div class="bg-muted text-muted-foreground flex size-6 items-center justify-center rounded-full">
								<UserRoundIcon class="size-3.5" />
							</div>
							<span class="text-muted-foreground">
								{booking.playerCount}
								{booking.playerCount === 1 ? "golfer" : "golfers"}
							</span>
						{/if}
					</div>
					{#if isPendingUnpaid}
						<CountdownTimer expiresAt={booking.expiresAt} />
					{/if}
				</div>
			</div>

			<div class="flex shrink-0 flex-row items-center justify-between gap-3 border-t pt-4 md:flex-col md:items-end md:border-t-0 md:border-l md:pt-0 md:pl-4">
				<div class="md:text-right">
					<p class="text-muted-foreground text-xs">Amount due</p>
					<p class={["text-base font-semibold tabular-nums", hasOutstanding && "text-destructive"]}>
						{formatCurrency(booking.amountOutstanding)}
					</p>
				</div>
				<div class="flex flex-wrap items-center justify-end gap-2">
					{#if isPendingUnpaid && payHref}
						<Button
							href={payHref}
							class="min-h-11"
							size="sm"
							aria-label={`${booking.amountPaid > 0 ? "Complete payment" : "Pay now"} for booking #${booking.id}`}
						>
							{booking.amountPaid > 0 ? "Complete payment" : "Pay now"}
						</Button>
					{:else if isExpired && rebookHref}
						<Button href={rebookHref} class="min-h-11" size="sm" aria-label={`Book again for booking #${booking.id}`}>Book again</Button>
					{/if}
					{#if canEdit && editHref}
						<Button href={editHref} variant="outline" class="min-h-11" size="sm" aria-label={`Edit booking #${booking.id}`}>
							<PencilIcon class="size-3.5" />
							Edit
						</Button>
					{/if}
					<Button href={detailHref} class="min-h-11" size="sm" aria-label={`View booking #${booking.id}`}>View booking</Button>
				</div>
			</div>
		</div>
	</Card.Content>
</Card.Root>

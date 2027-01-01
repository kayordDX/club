<script lang="ts">
	import { page } from "$app/state";
	import { resolve } from "$app/paths";
	import type { ResolvedPathname } from "$app/types";

	import { Alert, AlertDialog, Badge, Button, Card, Table } from "@kayord/ui";
	import { CalendarDaysIcon, ChevronLeftIcon, Clock3Icon, MapPinIcon, StoreIcon, UserRoundIcon } from "@lucide/svelte";
	import { BookingStatusEnum } from "#lib/api/index.js";
	import { bookingGet, bookingGetPath, bookingUpdateStatus } from "#lib/api/remote/booking.remote.js";
	import { facilityPaymentMethods } from "#lib/api/remote/facility.remote.js";
	import BookingPayments from "#lib/components/booking-payments.svelte";
	import BookingExtras from "#lib/components/BookingExtras.svelte";
	import { formatCurrency, formatDate, formatTime } from "#lib/booking/format.js";
	import CountdownTimer from "#lib/components/CountdownTimer.svelte";
	import { toast } from "svelte-sonner";
	import { goto } from "$app/navigation";
	import { canReturnToBasket, getBasketUrl } from "./navigation";

	const slug = page.params.slug ?? "";
	const facilityId = Number(page.params.id) || 0;
	const bookingId = Number(page.params.bookingId) || 0;

	let booking = $state(await bookingGet(bookingId));
	async function refreshBooking() {
		await bookingGet(bookingId).refresh();
		booking = await bookingGet(bookingId);
	}
	const path = await bookingGetPath(bookingId);
	const paymentMethods = await facilityPaymentMethods(facilityId);

	const players = $derived(booking.slotContractBookings ?? []);
	const extras = $derived(booking.extraBookings ?? []);
	const playersTotal = $derived(players.reduce((sum, player) => sum + (player.slotContract?.price ?? 0), 0));
	const extrasTotal = $derived(extras.reduce((sum, extra) => sum + (extra.extra?.price ?? 0) * (extra.amount ?? 0), 0));
	const subtotal = $derived(playersTotal + extrasTotal);

	let isPaying = $state(false);
	let isCancelling = $state(false);
	let openCancelBookingDialog = $state(false);
	let cancelError = $state("");

	let editable = $state(false);
	const bookingHref: ResolvedPathname = resolve(`bookings/${bookingId}`);
	const basketUrl: ResolvedPathname = $derived(
		getBasketUrl({
			slug,
			facilityId,
			searchParams: page.url.searchParams,
			booking,
		})
	);
	const canGoBack = $derived(editable && canReturnToBasket(booking) && booking.bookingStatusId === BookingStatusEnum.Pending);
	const busy = $derived(isPaying || isCancelling);

	const requestCancelBooking = () => {
		cancelError = "";
		openCancelBookingDialog = true;
	};

	const cancelBooking = async () => {
		if (isCancelling) return;
		isCancelling = true;
		cancelError = "";
		let cancelled = false;
		try {
			await bookingUpdateStatus({ bookingId, status: BookingStatusEnum.Cancelled });
			cancelled = true;
			openCancelBookingDialog = false;
			toast.info("Booking cancelled");
		} catch (error) {
			console.error("Failed to cancel booking:", error);
			cancelError = "We couldn't cancel this booking. Please try again.";
		} finally {
			isCancelling = false;
		}
		if (!cancelled) return;
		if (basketUrl) await goto(basketUrl);
		else await goto(resolve(`outlet/${slug}/${facilityId}`));
	};

	const goToEditBooking = () => {
		goto(resolve(`bookings/${bookingId}/edit`));
	};
</script>

<div class="mx-auto flex w-full flex-col gap-6">
	<div class="grid gap-4 pt-4">
		<Card.Root class="border-border/60 overflow-hidden border shadow-sm">
			<Card.Header class="border-border/60  border-b">
				<div class="flex flex-col gap-3 md:flex-row md:items-start md:justify-between">
					<div class="space-y-2">
						<Card.Title class="text-2xl">Payment details</Card.Title>
						<Card.Description>
							{#if booking.bookingStatusId === BookingStatusEnum.Pending}
								Your booking is pending. Complete payment before the hold expires, or your places will be released.
							{:else if booking.bookingStatusId === BookingStatusEnum.Confirmed}
								Your booking is confirmed.
							{:else if booking.bookingStatusId === BookingStatusEnum.Cancelled}
								Your booking has been cancelled.
							{:else if booking.bookingStatusId === BookingStatusEnum.Expired}
								Your booking has expired.
							{/if}
						</Card.Description>
						{#if booking.bookingStatusId === BookingStatusEnum.Pending}
							<p class="text-muted-foreground text-sm">
								Your places are held until the countdown expires. Pay online with an available payment method or redeem an eligible voucher below.
							</p>
						{/if}
						{#if booking.expiresAt && booking.bookingStatusId === BookingStatusEnum.Pending}
							<CountdownTimer expiresAt={booking.expiresAt} />
						{/if}
					</div>
				</div>
			</Card.Header>
			<Card.Content>
				<div class="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
					<div class="rounded-2xl border p-4">
						<div class="text-muted-foreground flex items-center gap-2 text-xs tracking-[0.18em] uppercase">
							<CalendarDaysIcon class="size-4" />
							Date
						</div>
						<p class="mt-3 text-sm font-semibold">
							{formatDate(booking.slotContractBookings?.[0]?.slotContract?.slot?.startDatetime)}
						</p>
					</div>
					<div class="rounded-2xl border p-4">
						<div class="text-muted-foreground flex items-center gap-2 text-xs tracking-[0.18em] uppercase">
							<Clock3Icon class="size-4" />
							Time
						</div>
						<p class="mt-3 text-sm font-semibold">
							{formatTime(booking.slotContractBookings?.[0]?.slotContract?.slot?.startDatetime)}
						</p>
					</div>
					<div class="rounded-2xl border p-4">
						<div class="text-muted-foreground flex items-center gap-2 text-xs tracking-[0.18em] uppercase">
							<UserRoundIcon class="size-4" />
							Golfers
						</div>
						<p class="mt-3 text-sm font-semibold">
							<Badge>{booking.slotContractBookings.length}</Badge>
						</p>
					</div>
				</div>

				<div class="mt-4 flex flex-wrap items-center gap-x-6 gap-y-2 rounded-2xl border p-4 text-sm">
					<span class="text-muted-foreground flex items-center gap-2">
						<StoreIcon class="size-4" />
						Outlet:
						<span class="text-foreground font-semibold">{path.outletName ?? "—"}</span>
					</span>
					<span class="text-muted-foreground flex items-center gap-2">
						<MapPinIcon class="size-4" />
						Facility:
						<span class="text-foreground font-semibold">{path.facilityName ?? "—"}</span>
					</span>
				</div>

				<div class="mt-8 mb-2 flex items-center justify-between gap-4">
					<div class="text-muted-foreground">Booking summary</div>
					{#if booking.user}
						<div class="text-muted-foreground text-sm">
							Booked by
							<span class="text-foreground font-semibold">
								{booking.user.firstName}
								{booking.user.lastName}
							</span>
						</div>
					{/if}
				</div>

				<Card.Root class="overflow-hidden p-0">
					<Table.Root>
						<Table.Header>
							<Table.Row>
								<Table.Head>Golfer</Table.Head>
								<Table.Head>Rate</Table.Head>
								<Table.Head class="text-right">Price</Table.Head>
							</Table.Row>
						</Table.Header>
						<Table.Body>
							{#each players as player (player.id)}
								<Table.Row>
									<Table.Cell class="font-medium">{player.name}</Table.Cell>
									<Table.Cell class="text-muted-foreground">
										{#if player.slotContract}
											{player.slotContract.contractName}
											{#if player.slotContract.description}
												{player.slotContract.description}{/if}
										{:else}
											—
										{/if}
									</Table.Cell>
									<Table.Cell class="text-right">{formatCurrency(player.slotContract?.price)}</Table.Cell>
								</Table.Row>
							{/each}
						</Table.Body>
					</Table.Root>

					<div class="border-t px-6 py-4">
						<div class="flex items-center justify-between gap-4 text-sm">
							<span class="text-muted-foreground">Subtotal</span>
							<span>{formatCurrency(subtotal)}</span>
						</div>
						<div class="mt-2 flex items-center justify-between gap-4 text-sm">
							<span class="text-muted-foreground">Paid</span>
							<span>{formatCurrency(booking.amountPaid)}</span>
						</div>
						<div class="mt-3 flex items-center justify-between gap-4 border-t pt-3 text-base font-semibold">
							<span>Outstanding</span>
							<span>{formatCurrency(booking.amountOutstanding)}</span>
						</div>
					</div>
				</Card.Root>

				{#if extras.length}
					<BookingExtras {extras} />
				{/if}

				<BookingPayments
					{bookingId}
					{booking}
					methods={paymentMethods}
					onrefresh={refreshBooking}
					onbusy={(busy) => (isPaying = busy)}
					oneditable={(value) => (editable = value)}
				/>
			</Card.Content>
			<Card.Footer class="flex flex-wrap items-center justify-between gap-2 border-t">
				<div class="flex flex-wrap gap-2">
					{#if canGoBack}
						<Button onclick={goToEditBooking} variant="outline" disabled={busy}>
							<ChevronLeftIcon class="size-4" />
							Back to edit
						</Button>
						<Button onclick={requestCancelBooking} variant="destructive" disabled={busy}>Cancel booking</Button>
					{/if}
				</div>
				<Button href={bookingHref} variant={canGoBack ? "outline" : "default"} disabled={isCancelling}>View booking</Button>
			</Card.Footer>
		</Card.Root>
	</div>

	<AlertDialog.Root
		open={openCancelBookingDialog}
		onOpenChange={(open) => {
			if (!isCancelling) openCancelBookingDialog = open;
		}}
	>
		<AlertDialog.Content>
			<AlertDialog.Header>
				<AlertDialog.Title>Cancel this booking?</AlertDialog.Title>
				<AlertDialog.Description>
					Cancelling booking #{bookingId} releases your held places. You will need to book again if you change your mind.
				</AlertDialog.Description>
			</AlertDialog.Header>
			{#if cancelError}
				<Alert.Root variant="destructive">
					<Alert.Title>Booking not cancelled</Alert.Title>
					<Alert.Description>{cancelError}</Alert.Description>
				</Alert.Root>
			{/if}
			<AlertDialog.Footer>
				<AlertDialog.Cancel disabled={isCancelling}>Keep booking</AlertDialog.Cancel>
				<Button variant="destructive" onclick={cancelBooking} disabled={isCancelling}>{isCancelling ? "Cancelling..." : "Cancel booking"}</Button>
			</AlertDialog.Footer>
		</AlertDialog.Content>
	</AlertDialog.Root>
</div>

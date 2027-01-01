<script lang="ts">
	import { BookIcon, PencilIcon } from "@lucide/svelte";
	import { resolve } from "$app/paths";
	import { page } from "$app/state";
	import PageHeading from "#lib/components/PageHeading.svelte";
	import BookingDetails from "#lib/components/booking/booking-details.svelte";
	import BookingSuccessfulPayments from "#lib/components/booking/booking-successful-payments.svelte";
	import CountdownTimer from "#lib/components/CountdownTimer.svelte";
	import { BookingStatusEnum, type BookingPathDTO } from "#lib/api/index.js";
	import { bookingGet, bookingGetPath } from "#lib/api/remote/booking.remote.js";
	import { getBookingPayUrl, getBookingRebookUrl } from "#lib/booking/payUrl.js";
	import { Button } from "@kayord/ui";

	const bookingId = Number(page.params.id) || 0;
	const booking = await bookingGet(bookingId);
	// Older cancelled bookings may no longer have slot data.
	const path: BookingPathDTO | undefined = await bookingGetPath(bookingId).catch(() => undefined);
	const editHref = resolve(`bookings/${bookingId}/edit`);
	const canEdit = booking.bookingStatusId === BookingStatusEnum.Pending;
	const isPendingUnpaid = booking.bookingStatusId === BookingStatusEnum.Pending && !booking.isPaid && booking.amountOutstanding > 0;
	const isExpired = booking.bookingStatusId === BookingStatusEnum.Expired;
	const payHref = path && isPendingUnpaid ? getBookingPayUrl(bookingId, path, booking.slotContractBookings?.length ?? 0) : undefined;
	const rebookHref = isExpired ? getBookingRebookUrl(path ?? {}) : undefined;
</script>

<div class="m-4 space-y-6">
	<div class="flex flex-wrap items-start justify-between gap-4">
		<PageHeading title="Booking" description={`Booking #${bookingId}`} icon={BookIcon} />
		<div class="flex flex-wrap items-center gap-3">
			{#if isPendingUnpaid}
				<CountdownTimer expiresAt={booking.expiresAt} />
			{/if}
			{#if isPendingUnpaid && payHref}
				<Button href={payHref} class="min-h-11">{booking.amountPaid > 0 ? "Complete payment" : "Pay now"}</Button>
			{/if}
			{#if isExpired && rebookHref}
				<Button href={rebookHref} class="min-h-11">Book again</Button>
			{/if}
			{#if canEdit}
				<Button href={editHref} class="min-h-11"><PencilIcon class="size-4" />Edit booking</Button>
			{/if}
		</div>
	</div>
	<BookingDetails {booking} {path} participantSingular="Golfer" participantPlural="Golfers" />
	<BookingSuccessfulPayments {bookingId} />
</div>

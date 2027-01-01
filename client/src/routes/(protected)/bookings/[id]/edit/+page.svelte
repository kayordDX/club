<script lang="ts">
	import { page } from "$app/state";
	import { resolve } from "$app/paths";
	import { goto } from "$app/navigation";
	import type { ResolvedPathname } from "$app/types";

	import { BookingStatusEnum } from "#lib/api/index.js";
	import { bookingGet, bookingGetPath, bookingUpdate, bookingGetUser } from "#lib/api/remote/booking.remote.js";
	import { getBookingPayUrl } from "#lib/booking/payUrl.js";
	import { formatDate } from "#lib/booking/format.js";
	import BookingBreadcrumbs from "#lib/components/BookingBreadcrumbs.svelte";
	import CustomerBookingForm from "#lib/components/booking/CustomerBookingForm.svelte";
	import CountdownTimer from "#lib/components/CountdownTimer.svelte";
	import PageHeading from "#lib/components/PageHeading.svelte";
	import { Alert, Badge, Button } from "@kayord/ui";
	import { ChevronLeftIcon, PencilIcon } from "@lucide/svelte";
	import { buildExtras, buildPlayers } from "#lib/booking/bookingForm.js";

	const bookingId = Number(page.params.id) || 0;
	const booking = await bookingGet(bookingId);
	const path = await bookingGetPath(bookingId);

	const isPending = booking.bookingStatus?.id === BookingStatusEnum.Pending;
	const bookingHref: ResolvedPathname = resolve(`bookings/${bookingId}`);

	const slotId = booking.slotContractBookings?.[0]?.slotContract?.slotId ?? "";
	const slotStartDatetime = booking.slotContractBookings?.[0]?.slotContract?.slot?.startDatetime ?? null;
	const slotEndDatetime = booking.slotContractBookings?.[0]?.slotContract?.slot?.endDatetime ?? null;
	const slotDate = slotStartDatetime?.slice(0, 10) ?? "";
	const facilityId = booking.slotContractBookings?.[0]?.slotContract?.slot?.facilityId ?? 0;
	const ownPlayerCount = booking.slotContractBookings?.length ?? 0;
	const preservedContracts = [
		...new Map(
			(booking.slotContractBookings ?? []).map((player) => [
				player.slotContractId,
				{
					id: player.slotContractId,
					contractName: player.slotContract?.contractName ?? "Existing rate / option",
					description: player.slotContract?.description,
					price: player.slotContract?.price ?? 0,
				},
			])
		).values(),
	];

	let isSubmitting = $state(false);
	let submitError = $state("");

	const handleSubmit = async ({
		players,
		extras,
	}: {
		players: { userId?: string; name: string; cellNo: string; email: string; contractId: string }[];
		extras: { id: number; amount: number }[];
	}) => {
		try {
			isSubmitting = true;
			submitError = "";
			await bookingUpdate({
				id: bookingId,
				body: {
					bookings: players.map((player) => ({
						slotId,
						slotContractId: Number(player.contractId),
						...(player.userId ? { userId: player.userId } : {}),
						name: player.name,
						cellphone: player.cellNo,
						email: player.email,
					})),
					extras: extras.map((extra) => ({
						extraId: extra.id,
						amount: extra.amount,
					})),
				},
			});

			void bookingGet(bookingId).refresh();
			void bookingGetUser().refresh();
			const nextHref: ResolvedPathname = path ? getBookingPayUrl(bookingId, path, players.length) : bookingHref;
			await goto(nextHref);
		} catch (error) {
			const message =
				error instanceof Error && error.cause
					? String(error.cause)
					: error instanceof Error && error.message
						? error.message
						: "Failed to update booking. Please try again.";
			submitError = message;
		} finally {
			isSubmitting = false;
		}
	};
</script>

<div class="m-2">
	<BookingBreadcrumbs {bookingId} {path} slotCount={ownPlayerCount}>
		<PageHeading title="Edit Booking" description={`Booking #${bookingId}`} icon={PencilIcon} />

		{#if !isPending}
			<div class="mt-8">
				<Alert.Root variant="default">
					<Alert.Title>Booking can't be edited</Alert.Title>
					<Alert.Description>
						Only pending bookings can be edited. This booking is currently {booking.bookingStatus?.name ?? "unknown"}.
					</Alert.Description>
				</Alert.Root>

				<div class="mt-4 flex gap-2">
					<Button href={bookingHref} variant="outline">
						<ChevronLeftIcon class="size-4" />
						Back to booking
					</Button>
				</div>
			</div>
		{:else}
			<div class="mx-auto mt-4 flex w-full flex-col gap-6">
				<CustomerBookingForm
					title="Edit booking details"
					description="Update the golfer details, review the summary, and save your changes. Payment can be completed from the pay page after saving."
					submitLabel="Save changes"
					submittingLabel="Saving..."
					{isSubmitting}
					{submitError}
					backHref={bookingHref}
					backLabel="Back to booking"
					{slotId}
					{facilityId}
					date={slotDate}
					dateLabel={formatDate(slotStartDatetime)}
					{slotStartDatetime}
					{slotEndDatetime}
					initialPlayers={buildPlayers(booking)}
					initialExtras={buildExtras(booking)}
					{preservedContracts}
					{ownPlayerCount}
					onSubmit={handleSubmit}
				>
					{#snippet headerExtra()}
						{#if booking.expiresAt}
							<CountdownTimer expiresAt={booking.expiresAt} />
						{/if}
					{/snippet}
					{#snippet statusExtra()}
						<Badge variant="outline">Status: {booking.bookingStatus?.name}</Badge>
					{/snippet}
				</CustomerBookingForm>
			</div>
		{/if}
	</BookingBreadcrumbs>
</div>

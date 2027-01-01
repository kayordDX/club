<script lang="ts">
	import { goto } from "$app/navigation";
	import { resolve } from "$app/paths";
	import { page } from "$app/state";
	import type { ResolvedPathname } from "$app/types";

	import { bookingCreate } from "#lib/api/remote/booking.remote.js";
	import { createPlayers } from "#lib/booking/players.js";
	import { getRemoteErrorMessage } from "#lib/booking/errors.js";
	import { formatFacilityDateString } from "#lib/booking/date.js";
	import CustomerBookingForm from "#lib/components/booking/CustomerBookingForm.svelte";
	import { Button, Card, Empty } from "@kayord/ui";
	import { ChevronLeftIcon } from "@lucide/svelte";

	const slug = page.params.slug ?? "";
	const facilityId = Number(page.params.id) || 0;
	const slotId = page.params.slot ?? "";
	const slotCount = Math.max(1, Number(page.url.searchParams.get("slotCount")) || 1);
	const selectedDate = page.url.searchParams.get("date") ?? "";
	const facilityHref = (
		selectedDate ? `${resolve(`outlet/${slug}/${facilityId}`)}?date=${selectedDate}` : resolve(`outlet/${slug}/${facilityId}`)
	) as ResolvedPathname;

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
			const bookings = players.map((player) => ({
				slotId,
				slotContractId: Number(player.contractId),
				...(player.userId ? { userId: player.userId } : {}),
				name: player.name,
				cellphone: player.cellNo,
				email: player.email,
			}));

			const bookingResponse = await bookingCreate({
				bookings,
				extras: extras.map((extra) => ({
					extraId: extra.id,
					amount: extra.amount,
				})),
			});

			const paymentParams = new URLSearchParams({
				slotId,
				slotCount: slotCount.toString(),
				date: selectedDate,
			});
			await goto(`${resolve(`outlet/${slug}/${facilityId}/booking/${bookingResponse.id}/pay`)}?${paymentParams.toString()}` as ResolvedPathname);
		} catch (error) {
			submitError = getRemoteErrorMessage(error, "We couldn't create your booking. Check your details and try again.");
		} finally {
			isSubmitting = false;
		}
	};
</script>

<div class="mx-auto flex w-full flex-col gap-6">
	<div class="grid gap-4 pt-4">
		{#if !selectedDate}
			<Card.Root class="border-border/60 overflow-hidden border shadow-sm">
				<Card.Content class="p-6">
					<Empty.Root>
						<Empty.Header>
							<Empty.Title>Select a date first</Empty.Title>
							<Empty.Description>Choose a date on the facility page before continuing with golfer details.</Empty.Description>
						</Empty.Header>
						<Empty.Content>
							<Button href={facilityHref} variant="outline">
								<ChevronLeftIcon class="size-4" />
								Back to tee times
							</Button>
						</Empty.Content>
					</Empty.Root>
				</Card.Content>
			</Card.Root>
		{:else}
			<CustomerBookingForm
				title="Add each golfer's details"
				description={`Confirm the details for all ${slotCount} places, review the total, and continue to payment.`}
				submitLabel="Book"
				submittingLabel="Creating..."
				{isSubmitting}
				{submitError}
				backHref={facilityHref}
				backLabel="Back to tee times"
				{slotId}
				{facilityId}
				date={selectedDate}
				dateLabel={formatFacilityDateString(selectedDate)}
				initialPlayers={createPlayers(slotCount)}
				initialExtras={[]}
				onSubmit={handleSubmit}
			/>
		{/if}
	</div>
</div>

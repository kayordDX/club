<script lang="ts">
	import { Button, Skeleton } from "@kayord/ui";
	import { BuildingIcon } from "@lucide/svelte";
	import { parseDate, today, getLocalTimeZone } from "@internationalized/date";
	import { page } from "$app/state";
	import { goto } from "$app/navigation";
	import type { ResolvedPathname } from "$app/types";
	import { resolve } from "$app/paths";
	import { createSearchParamsSchema, useSearchParams } from "runed/kit";
	import { slotAvailable, slotGetAll } from "#lib/api/remote/slot.remote.js";
	import { toast } from "svelte-sonner";
	import { useUser } from "#lib/auth.js";
	import PublicSlots from "#lib/components/schedule/public-slots.svelte";
	import ScheduleDateNavigation from "#lib/components/schedule/schedule-date-navigation.svelte";
	import PageBoundary from "#lib/components/PageBoundary.svelte";

	const searchParamsSchema = createSearchParamsSchema({
		date: { type: "string", default: today(getLocalTimeZone()).toString() },
	});

	const params = useSearchParams(searchParamsSchema, { noScroll: true });

	const value = $derived.by(() => {
		try {
			return parseDate(params.date);
		} catch {
			return today(getLocalTimeZone());
		}
	});

	const user = useUser();
	const slots = $derived(slotGetAll({ facilityId: Number(page.params.id), date: value.toDate("UTC").toISOString() }));

	const createBooking = async (slotId: string, slotCount: number, date: string) => {
		try {
			const isAvailable = await slotAvailable({ id: slotId, slotCount });
			if (!isAvailable) {
				toast.error("Not enough slots available");
				await slots.refresh();
				return;
			}
			const pathname = resolve("/(protected)/outlet/[slug]/[id]/slot/[slot]", {
				slug: page.params.slug ?? "",
				id: page.params.id ?? "",
				slot: slotId,
			});
			const href = `${pathname}?${new URLSearchParams({ slotCount: String(slotCount), date })}` as ResolvedPathname;
			if (user) await goto(href);
			else window.location.href = `/auth/login?next=${encodeURIComponent(href)}`;
		} catch {
			toast.error("Unable to verify slot availability. Please try again.");
		}
	};
</script>

<div class="flex flex-wrap items-center justify-between gap-3 px-1 py-3">
	<ScheduleDateNavigation {value} onChange={(date) => (params.date = date)} />

	<div class="flex items-center gap-2">
		<Button href={resolve(`outlet/${page.params.slug}/${page.params.id}/facility`)}>
			<BuildingIcon />
			<span class="hidden sm:inline"> Facility </span>
		</Button>
	</div>
</div>
<div class="px-1">
	<PageBoundary>
		{#if slots.loading}
			<div class="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
				<Skeleton class="h-25 w-full" />
				<Skeleton class="h-25 w-full" />
				<Skeleton class="h-25 w-full" />
				<Skeleton class="h-25 w-full" />
				<Skeleton class="h-25 w-full" />
				<Skeleton class="h-25 w-full" />
			</div>
		{:else}
			<PublicSlots slots={await slots} selectedDate={value.toString()} onBook={createBooking} />
		{/if}
	</PageBoundary>
</div>

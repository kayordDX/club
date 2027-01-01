<script lang="ts">
	import { resolve } from "$app/paths";
	import PageHeading from "#lib/components/PageHeading.svelte";
	import BookingCard from "#lib/components/booking/booking-card.svelte";
	import { Alert, Button, Empty, Input, Select, Skeleton, Tabs } from "@kayord/ui";
	import { BookIcon, CalendarDaysIcon, SearchIcon } from "@lucide/svelte";
	import { BookingStatusEnum, type BookingSummaryDTO, type PaginatedListOfBookingSummaryDTO } from "#lib/api/index.js";
	import { bookingGetUser } from "#lib/api/remote/booking.remote.js";
	import { BOOKING_STATUS_OPTIONS, statusLabel } from "#lib/booking/status.js";
	import { buildBookingFilters } from "#lib/booking/querykit.js";

	type BookingTab = "upcoming" | "past";

	const PAGE_SIZE = 10;

	let activeTab = $state<BookingTab>("upcoming");
	let pageIndex = $state(0);
	let statusValue = $state("all");
	let status = $derived(statusValue === "all" ? null : Number(statusValue));
	let searchInput = $state("");
	let search = $state("");
	let retryKey = $state(0);

	$effect(() => {
		const value = searchInput;
		const timer = setTimeout(() => {
			search = value;
			pageIndex = 0;
		}, 350);
		return () => clearTimeout(timer);
	});

	const params = $derived.by(() => {
		const p: Record<string, string | number> = {
			page: pageIndex + 1,
			pageSize: PAGE_SIZE,
			scope: activeTab,
			sorts: activeTab === "upcoming" ? "slotStartDatetime" : "-slotStartDatetime",
		};
		const filters = buildBookingFilters({ status, search });
		if (filters) p.filters = filters;
		return p;
	});

	let result = $state<PaginatedListOfBookingSummaryDTO | undefined>();
	let isLoading = $state(true);
	let loadError = $state(false);
	let requestId = 0;

	$effect(() => {
		const p = params;
		void retryKey;
		const currentRequest = ++requestId;
		isLoading = true;
		loadError = false;
		bookingGetUser(p)
			.then((response) => {
				if (currentRequest !== requestId) return;
				result = response;
				isLoading = false;
			})
			.catch(() => {
				if (currentRequest !== requestId) return;
				loadError = true;
				isLoading = false;
			});
	});

	const bookings = $derived(result?.items ?? []);
	const hasFilters = $derived(search.trim().length > 0 || status !== null);

	function selectTab(value: string) {
		activeTab = value === "past" ? "past" : "upcoming";
		pageIndex = 0;
	}

	function clearFilters() {
		searchInput = "";
		search = "";
		statusValue = "all";
		pageIndex = 0;
	}

	const detailHref = (bookingId: number) => resolve(`bookings/${bookingId}`);
	const editHref = (booking: BookingSummaryDTO) => (booking.bookingStatusId === BookingStatusEnum.Pending ? resolve(`bookings/${booking.id}/edit`) : undefined);
</script>

<div class="m-4 mx-auto max-w-4xl space-y-6">
	<div class="flex flex-wrap items-end justify-between gap-4">
		<PageHeading title="My bookings" description="Your upcoming games and past bookings at a glance." icon={BookIcon} />
		<Button href={resolve("")} variant="outline"><CalendarDaysIcon class="size-4" />Find a court</Button>
	</div>

	<Tabs.Root value={activeTab} onValueChange={selectTab} class="gap-4">
		<div class="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
			<Tabs.List>
				<Tabs.Trigger value="upcoming" class="px-3">Upcoming</Tabs.Trigger>
				<Tabs.Trigger value="past" class="px-3">Past</Tabs.Trigger>
			</Tabs.List>

			<div class="flex flex-wrap items-center gap-2">
				<div class="relative">
					<SearchIcon class="text-muted-foreground absolute top-1/2 left-3 size-4 -translate-y-1/2" />
					<Input type="search" placeholder="Search booking #" aria-label="Search booking number" bind:value={searchInput} class="h-11 w-full pl-9 sm:w-44" />
				</div>
				<Select.Root
					type="single"
					value={statusValue}
					onValueChange={(value) => {
						statusValue = value ?? "all";
						pageIndex = 0;
					}}
				>
					<Select.Trigger class="h-11 w-36" aria-label="Filter by status">
						{status ? statusLabel(status) : "All statuses"}
					</Select.Trigger>
					<Select.Content>
						<Select.Item value="all" label="All statuses">All statuses</Select.Item>
						{#each BOOKING_STATUS_OPTIONS as option (option.value)}
							<Select.Item value={String(option.value)} label={option.label}>{option.label}</Select.Item>
						{/each}
					</Select.Content>
				</Select.Root>
			</div>
		</div>

		{#if isLoading}
			<div class="space-y-3" aria-label="Loading bookings">
				{#each Array(3) as _, index (index)}
					<Skeleton class="h-36 w-full rounded-xl" />
				{/each}
			</div>
		{:else if loadError}
			<Alert.Root variant="destructive">
				<Alert.Title>Unable to load bookings</Alert.Title>
				<Alert.Description>Check your connection and try again.</Alert.Description>
				<Button variant="outline" size="sm" class="mt-3" onclick={() => (retryKey += 1)}>Try again</Button>
			</Alert.Root>
		{:else if bookings.length === 0}
			<Empty.Root class="rounded-xl border border-dashed">
				<Empty.Header>
					<Empty.Media variant="icon"><CalendarDaysIcon /></Empty.Media>
					<Empty.Title>{hasFilters ? "No bookings match your filters" : activeTab === "upcoming" ? "No upcoming bookings" : "No past bookings"}</Empty.Title>
					<Empty.Description>
						{hasFilters
							? "Try another booking number or clear the status filter."
							: activeTab === "upcoming"
								? "Ready for your next game? Find a club and book a tee time."
								: "Completed, cancelled, and expired bookings will appear here."}
					</Empty.Description>
				</Empty.Header>
				{#if hasFilters}
					<Empty.Content>
						<Button variant="outline" onclick={clearFilters}>Clear filters</Button>
					</Empty.Content>
				{:else if activeTab === "upcoming"}
					<Empty.Content>
						<Button href={resolve("")}>Find a court</Button>
					</Empty.Content>
				{/if}
			</Empty.Root>
		{:else}
			<div class="space-y-3">
				{#each bookings as booking (booking.id)}
					<BookingCard {booking} detailHref={detailHref(booking.id)} editHref={editHref(booking)} />
				{/each}
			</div>

			{#if result && result.totalCount > 0}
				<div class="flex flex-wrap items-center justify-between gap-2 pt-1 text-sm">
					<p class="text-muted-foreground" role="status">
						Showing {bookings.length} of {result.totalCount}
						{result.totalCount === 1 ? "booking" : "bookings"}
						{#if result.totalPages > 1}<span> · Page {result.pageNumber} of {result.totalPages}</span>{/if}
					</p>
					{#if result.totalPages > 1}
						<div class="flex items-center gap-2">
							<Button variant="outline" class="min-h-11" disabled={!result.hasPreviousPage} onclick={() => (pageIndex = Math.max(0, pageIndex - 1))}>
								Previous
							</Button>
							<Button variant="outline" class="min-h-11" disabled={!result.hasNextPage} onclick={() => (pageIndex += 1)}>Next</Button>
						</div>
					{/if}
				</div>
			{/if}
		{/if}
	</Tabs.Root>
</div>

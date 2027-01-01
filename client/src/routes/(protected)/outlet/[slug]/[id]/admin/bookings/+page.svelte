<script lang="ts">
	import { onMount } from "svelte";
	import { browser } from "$app/env";
	import { createQuery } from "@tanstack/svelte-query";
	import { resolve } from "$app/paths";
	import { page } from "$app/state";
	import { createSearchParamsSchema, useSearchParams } from "runed/kit";
	import PageHeading from "#lib/components/PageHeading.svelte";
	import DateFilter from "#lib/components/DateFilter.svelte";
	import { adminBookingGetAll } from "#lib/api/remote/admin.remote.js";
	import type { AdminBookingDTO } from "#lib/api/index.js";
	import { BOOKING_STATUS_OPTIONS, statusBadgeVariant, statusLabel } from "#lib/booking/status.js";
	import { buildAdminBookingFilters, sortingToQueryKitSorts, type AdminPaymentState } from "#lib/booking/querykit.js";
	import { formatCurrency, formatDate, formatTime } from "#lib/booking/format.js";
	import { type ColumnDef, type PaginationState, type SortingState } from "@tanstack/svelte-table";
	import { DataTable, createShadTable, renderSnippet, type DataTableFeatures } from "@kayord/ui/data-table";
	import { Alert, Badge, Button, Card, Input, Select, Skeleton } from "@kayord/ui";
	import { BookIcon, CalendarDaysIcon, SearchIcon } from "@lucide/svelte";

	const facilityId = $derived(Number(page.params.id) || 0);

	const searchSchema = createSearchParamsSchema({
		status: { type: "string", default: "all" },
		booking: { type: "string", default: "" },
		customer: { type: "string", default: "" },
		payment: { type: "string", default: "all" },
		resource: { type: "string", default: "" },
		from: { type: "string", default: "" },
		to: { type: "string", default: "" },
	});
	const urlParams = useSearchParams(searchSchema, { noScroll: true, pushHistory: false });

	const controlledState = $state({
		pagination: { pageIndex: 0, pageSize: 10 } as PaginationState,
		sorting: [{ id: "slotStartDatetime", desc: true }] as SortingState,
	});
	let mobileView = $state(false);

	onMount(() => {
		const query = window.matchMedia("(max-width: 767px)");
		mobileView = query.matches;
		const update = (event: MediaQueryListEvent) => (mobileView = event.matches);
		query.addEventListener("change", update);
		return () => query.removeEventListener("change", update);
	});

	const statusValue = $derived(urlParams.status);
	const status = $derived(statusValue === "all" ? null : Number(statusValue));
	const paymentState = $derived(
		urlParams.payment === "paid" || urlParams.payment === "partial" || urlParams.payment === "unpaid" ? (urlParams.payment as AdminPaymentState) : "all"
	);
	const paymentLabel = $derived(
		paymentState === "paid" ? "Paid" : paymentState === "partial" ? "Partially paid" : paymentState === "unpaid" ? "Unpaid" : "All payment states"
	);

	let bookingInput = $state(urlParams.booking);
	let customerInput = $state(urlParams.customer);
	let resourceInput = $state(urlParams.resource);

	function applyTextFilter(key: "booking" | "customer" | "resource", value: string, trimmed: boolean) {
		urlParams[key] = trimmed ? value.trim() : value;
		controlledState.pagination.pageIndex = 0;
	}

	$effect(() => {
		const value = bookingInput;
		const timer = setTimeout(() => applyTextFilter("booking", value, true), 350);
		return () => clearTimeout(timer);
	});
	$effect(() => {
		const value = customerInput;
		const timer = setTimeout(() => applyTextFilter("customer", value, true), 350);
		return () => clearTimeout(timer);
	});
	$effect(() => {
		const value = resourceInput;
		const timer = setTimeout(() => applyTextFilter("resource", value, true), 350);
		return () => clearTimeout(timer);
	});

	const filters = $derived(
		buildAdminBookingFilters({
			status,
			bookingSearch: urlParams.booking,
			customerSearch: urlParams.customer,
			paymentState,
			resource: urlParams.resource,
			dateFrom: urlParams.from,
			dateTo: urlParams.to,
		})
	);
	const queryParams = $derived.by(() => {
		const p: Record<string, string | number> = {
			page: controlledState.pagination.pageIndex + 1,
			pageSize: controlledState.pagination.pageSize,
		};
		if (filters) p.filters = filters;
		const sorts = sortingToQueryKitSorts(controlledState.sorting);
		if (sorts) p.sorts = sorts;
		return p;
	});

	const bookings = createQuery(() => ({
		queryKey: ["admin-bookings", facilityId, queryParams],
		enabled: browser && facilityId > 0,
		queryFn: async () => {
			const request = adminBookingGetAll({ facilityId, params: queryParams });
			await request.refresh();
			return await request;
		},
	}));
	const data = $derived(bookings.data?.items ?? []);
	const rowCount = $derived(bookings.data?.totalCount ?? 0);
	const isLoading = $derived(bookings.isFetching);
	const noDataMessage = $derived(bookings.isError ? "Bookings could not be loaded" : "No bookings match your filters");

	function clearFilters() {
		bookingInput = "";
		customerInput = "";
		resourceInput = "";
		urlParams.status = "all";
		urlParams.booking = "";
		urlParams.customer = "";
		urlParams.payment = "all";
		urlParams.resource = "";
		urlParams.from = "";
		urlParams.to = "";
		controlledState.pagination.pageIndex = 0;
	}

	function manageHref(bookingId: number) {
		return resolve(`outlet/${page.params.slug}/${page.params.id}/admin/bookings/${bookingId}`);
	}

	const columns: ColumnDef<DataTableFeatures, AdminBookingDTO>[] = [
		{ header: "#", accessorKey: "id", size: 60 },
		{
			header: "Date",
			accessorKey: "slotStartDatetime",
			cell: (item) => formatDate(item.row.original.slotStartDatetime),
		},
		{
			header: "Time",
			id: "time",
			cell: (item) => `${formatTime(item.row.original.slotStartDatetime)} – ${formatTime(item.row.original.slotEndDatetime)}`,
			enableSorting: false,
		},
		{
			header: "Status",
			accessorKey: "bookingStatusId",
			cell: (item) => renderSnippet(statusCell, item.row.original),
		},
		{ header: "Booked by", accessorKey: "customerName", cell: (item) => item.row.original.customerName ?? "—", enableSorting: false },
		{ header: "Resource", accessorKey: "resourceName", cell: (item) => item.row.original.resourceName ?? "—", enableSorting: false },
		{ header: "Players", accessorKey: "playerCount", size: 80 },
		{
			header: "Outstanding",
			accessorKey: "amountOutstanding",
			cell: (item) => formatCurrency(item.row.original.amountOutstanding),
		},
		{
			header: "",
			id: "actions",
			cell: (item) => renderSnippet(manageCell, item.row.original),
			size: 10,
			enableSorting: false,
		},
	];

	const table = createShadTable({
		columns,
		controlledState,
		get data() {
			return data;
		},
		manualPagination: true,
		manualFiltering: true,
		manualSorting: true,
		get rowCount() {
			return rowCount;
		},
		enableRowSelection: false,
	});
</script>

{#snippet statusCell(booking: AdminBookingDTO)}
	<Badge variant={statusBadgeVariant(booking.bookingStatusId)}>{statusLabel(booking.bookingStatusId)}</Badge>
{/snippet}

{#snippet manageCell(booking: AdminBookingDTO)}
	<Button href={manageHref(booking.id)} variant="outline" size="sm" class="min-h-11" aria-label={`Manage booking #${booking.id}`}>Manage</Button>
{/snippet}

{#snippet mobileBookingCard(booking: AdminBookingDTO)}
	<Card.Root class="gap-3 p-4" data-testid={`admin-booking-card-${booking.id}`}>
		<div class="flex items-start justify-between gap-3">
			<div class="min-w-0">
				<p class="font-semibold">Booking #{booking.id}</p>
				<p class="text-muted-foreground text-sm">
					{formatDate(booking.slotStartDatetime)} · {formatTime(booking.slotStartDatetime)}–{formatTime(booking.slotEndDatetime)}
				</p>
			</div>
			<Badge variant={statusBadgeVariant(booking.bookingStatusId)}>{statusLabel(booking.bookingStatusId)}</Badge>
		</div>
		<dl class="grid grid-cols-2 gap-x-3 gap-y-2 text-sm">
			<div>
				<dt class="text-muted-foreground">Customer</dt>
				<dd>{booking.customerName ?? "—"}</dd>
			</div>
			<div>
				<dt class="text-muted-foreground">Resource</dt>
				<dd>{booking.resourceName ?? "—"}</dd>
			</div>
			<div>
				<dt class="text-muted-foreground">Players</dt>
				<dd>{booking.playerCount}</dd>
			</div>
			<div>
				<dt class="text-muted-foreground">Outstanding</dt>
				<dd>{formatCurrency(booking.amountOutstanding)}</dd>
			</div>
		</dl>
		<Button href={manageHref(booking.id)} variant="outline" class="min-h-11 w-full" aria-label={`Manage mobile booking #${booking.id}`}>Manage booking</Button>
	</Card.Root>
{/snippet}

{#snippet filtersToolbar()}
	<div class="flex flex-wrap items-end gap-3">
		<div class="relative">
			<SearchIcon class="text-muted-foreground absolute top-1/2 left-3 size-4 -translate-y-1/2" />
			<Input type="search" aria-label="Search booking number" placeholder="Search booking #" bind:value={bookingInput} class="h-11 w-44 pl-9" />
		</div>
		<div class="relative">
			<SearchIcon class="text-muted-foreground absolute top-1/2 left-3 size-4 -translate-y-1/2" />
			<Input
				type="search"
				aria-label="Search customer name, email or phone"
				placeholder="Customer name, email or phone"
				bind:value={customerInput}
				class="h-11 w-56 pl-9"
			/>
		</div>
		<Select.Root
			type="single"
			value={statusValue}
			onValueChange={(v) => {
				urlParams.status = v ?? "all";
				controlledState.pagination.pageIndex = 0;
			}}
		>
			<Select.Trigger class="h-11 w-40" aria-label="Filter by status">{status ? statusLabel(status) : "All statuses"}</Select.Trigger>
			<Select.Content>
				<Select.Item value="all" label="All statuses">All statuses</Select.Item>
				{#each BOOKING_STATUS_OPTIONS as option (option.value)}
					<Select.Item value={String(option.value)} label={option.label}>{option.label}</Select.Item>
				{/each}
			</Select.Content>
		</Select.Root>
		<Select.Root
			type="single"
			value={paymentState}
			onValueChange={(v) => {
				urlParams.payment = v ?? "all";
				controlledState.pagination.pageIndex = 0;
			}}
		>
			<Select.Trigger class="h-11 w-44" aria-label="Filter by payment state">{paymentLabel}</Select.Trigger>
			<Select.Content>
				<Select.Item value="all" label="All payment states">All payment states</Select.Item>
				<Select.Item value="paid" label="Paid">Paid</Select.Item>
				<Select.Item value="partial" label="Partially paid">Partially paid</Select.Item>
				<Select.Item value="unpaid" label="Unpaid">Unpaid</Select.Item>
			</Select.Content>
		</Select.Root>
		<Input type="search" aria-label="Filter by resource" placeholder="Resource" bind:value={resourceInput} class="h-11 w-36" />
		<DateFilter
			id="booking-date-from"
			label="From date"
			value={urlParams.from}
			placeholder="From"
			onchange={(value) => {
				urlParams.from = value;
				controlledState.pagination.pageIndex = 0;
			}}
		/>
		<DateFilter
			id="booking-date-to"
			label="To date"
			value={urlParams.to}
			placeholder="To"
			onchange={(value) => {
				urlParams.to = value;
				controlledState.pagination.pageIndex = 0;
			}}
		/>
		<Button variant="ghost" class="min-h-11" onclick={clearFilters}>Clear filters</Button>
	</div>
{/snippet}

<div class="m-4 space-y-6">
	<div class="flex flex-wrap items-start justify-between gap-4">
		<PageHeading title="Bookings" description="View and manage bookings for this facility." icon={BookIcon} />

		<Button href={resolve(`outlet/${page.params.slug}/${page.params.id}/admin/schedule`)} variant="outline">
			<CalendarDaysIcon class="size-4" />Daily schedule
		</Button>
	</div>
	{#if bookings.isError}
		<Alert.Root variant="destructive">
			<Alert.Title>Unable to load bookings</Alert.Title>
			<Alert.Description>{bookings.error.message}</Alert.Description>
		</Alert.Root>
		<Button variant="outline" onclick={() => bookings.refetch()}>Retry</Button>
	{/if}
	<Card.Root class="min-w-0 p-4">
		{#if mobileView}
			<div class="space-y-4" data-testid="admin-bookings-mobile">
				{@render filtersToolbar()}
				{#if isLoading}
					<div class="space-y-3" aria-label="Loading bookings">
						{#each Array(3) as _, index (index)}
							<Skeleton class="h-40 w-full rounded-xl" />
						{/each}
					</div>
				{:else if data.length === 0}
					<p class="text-muted-foreground py-6 text-center text-sm">{noDataMessage}</p>
				{:else}
					<div class="space-y-3">
						{#each data as booking (booking.id)}
							{@render mobileBookingCard(booking)}
						{/each}
					</div>
					{#if bookings.data && bookings.data.totalCount > 0}
						<div class="flex flex-wrap items-center justify-between gap-2 text-sm">
							<p class="text-muted-foreground" role="status">
								Showing {data.length} of {bookings.data.totalCount}
								{bookings.data.totalCount === 1 ? "booking" : "bookings"}
							</p>
							<div class="flex items-center gap-2">
								<Button
									variant="outline"
									class="min-h-11"
									disabled={!bookings.data.hasPreviousPage}
									onclick={() => (controlledState.pagination.pageIndex = Math.max(0, controlledState.pagination.pageIndex - 1))}
								>
									Previous
								</Button>
								<Button variant="outline" class="min-h-11" disabled={!bookings.data.hasNextPage} onclick={() => (controlledState.pagination.pageIndex += 1)}>
									Next
								</Button>
							</div>
						</div>
					{/if}
				{/if}
			</div>
		{:else}
			<DataTable {table} headerClass="pb-2" {isLoading} {noDataMessage}>
				{#snippet leftToolbar()}
					{@render filtersToolbar()}
				{/snippet}
			</DataTable>
		{/if}
	</Card.Root>
</div>

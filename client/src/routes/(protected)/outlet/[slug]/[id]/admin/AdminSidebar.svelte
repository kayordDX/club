<script lang="ts">
	import { browser } from "$app/env";
	import { goto } from "$app/navigation";
	import { resolve } from "$app/paths";
	import { page } from "$app/state";
	import type { ResolvedPathname } from "$app/types";
	import { createQuery } from "@tanstack/svelte-query";
	import { outletGetBasic } from "#lib/api/remote/outlet.remote.js";
	import LogoButton from "#lib/components/LogoButton.svelte";
	import { Collapsible, Select, Sidebar } from "@kayord/ui";
	import { BookIcon, BuildingIcon, CalendarDaysIcon, ChevronLeftIcon, ChevronRightIcon } from "@lucide/svelte";

	const slug = $derived(page.params.slug ?? "");
	const id = $derived(page.params.id ?? "");
	const pathname = $derived(page.url.pathname);
	const outletQuery = createQuery(() => ({
		queryKey: ["outlet-basic", slug],
		enabled: browser && !!slug,
		queryFn: async () => {
			const request = outletGetBasic(slug);
			await request.refresh();
			return await request;
		},
	}));
	const facilities = $derived(outletQuery.data?.facilities ?? []);
	const currentFacilityName = $derived(facilities.find((facility) => String(facility.id) === id)?.name ?? "Facility");

	function switchFacility(value: string) {
		const nextId = Number(value);
		if (!nextId || String(nextId) === id) return;
		const adminPrefix = `/outlet/${slug}/${id}/admin`;
		const section = pathname.startsWith(adminPrefix) ? pathname.slice(adminPrefix.length) || "/bookings" : "/bookings";
		void goto(resolve(`outlet/${slug}/${nextId}/admin${section}`));
	}

	const facilityHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}`));
	const bookingsHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/bookings`));
	const scheduleHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/schedule`));
	const facilityContractsHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/contracts`));
	const facilityVouchersHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/vouchers`));
	const bulkUploadHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/facility/bulk-upload`));

	const within = (href: string) => pathname === href || pathname.startsWith(`${href}/`);

	// Auto-expand the facility section when the active route is inside it; manual toggling still works.
	let facilityOpen = $state(false);
	$effect(() => {
		if (within(facilityContractsHref) || within(facilityVouchersHref) || within(bulkUploadHref)) facilityOpen = true;
	});
</script>

<Sidebar.Root variant="sidebar">
	<Sidebar.Header class="p-0">
		<div class="border-border bg-card/50 flex h-14 items-center justify-between border-b p-2 backdrop-blur-sm">
			<LogoButton />
		</div>
	</Sidebar.Header>
	<Sidebar.Content class="px-1">
		{#if outletQuery.data}
			<div class="space-y-1 px-1 pb-2">
				<p class="text-muted-foreground truncate px-2 text-xs font-medium tracking-wide uppercase">{outletQuery.data.name}</p>
				{#if facilities.length > 1}
					<Select.Root type="single" value={id} onValueChange={(value) => value && switchFacility(value)}>
						<Select.Trigger class="h-11 w-full" aria-label="Switch facility">{currentFacilityName}</Select.Trigger>
						<Select.Content>
							{#each facilities as facility (facility.id)}
								<Select.Item value={String(facility.id)} label={facility.name ?? `Facility ${facility.id}`} />
							{/each}
						</Select.Content>
					</Select.Root>
				{:else}
					<div class="bg-muted/40 flex items-center gap-2 rounded-md border px-3 py-2 text-sm font-medium" data-testid="current-facility">
						<BuildingIcon class="text-muted-foreground size-4 shrink-0" />
						<span class="truncate">{currentFacilityName}</span>
					</div>
				{/if}
			</div>
		{/if}
		<Sidebar.Group class="gap-1">
			<Sidebar.GroupLabel>Management</Sidebar.GroupLabel>
			<Sidebar.Menu class="gap-1">
				<Sidebar.MenuItem>
					<Sidebar.MenuButton isActive={within(scheduleHref)}>
						{#snippet child({ props })}
							<a href={scheduleHref} {...props}>
								<CalendarDaysIcon />
								<span>Daily schedule</span>
							</a>
						{/snippet}
					</Sidebar.MenuButton>
				</Sidebar.MenuItem>
				<Sidebar.MenuItem>
					<Sidebar.MenuButton isActive={within(bookingsHref)}>
						{#snippet child({ props })}
							<a href={bookingsHref} {...props}>
								<BookIcon />
								<span>Bookings</span>
							</a>
						{/snippet}
					</Sidebar.MenuButton>
				</Sidebar.MenuItem>

				<Sidebar.MenuItem>
					<Collapsible.Root bind:open={facilityOpen}>
						<Collapsible.Trigger>
							{#snippet child({ props })}
								<Sidebar.MenuButton {...props} isActive={within(facilityContractsHref) || within(facilityVouchersHref) || within(bulkUploadHref)}>
									<BuildingIcon />
									<span>Facility</span>
									<ChevronRightIcon class={["ml-auto transition-transform", facilityOpen && "rotate-90"]} />
								</Sidebar.MenuButton>
							{/snippet}
						</Collapsible.Trigger>
						<Collapsible.Content>
							<Sidebar.MenuSub>
								<Sidebar.MenuSubItem>
									<Sidebar.MenuSubButton isActive={within(facilityContractsHref)}>
										{#snippet child({ props })}
											<a href={facilityContractsHref} {...props}>
												<span>Contracts</span>
											</a>
										{/snippet}
									</Sidebar.MenuSubButton>
								</Sidebar.MenuSubItem>
								<Sidebar.MenuSubItem>
									<Sidebar.MenuSubButton isActive={within(facilityVouchersHref)}>
										{#snippet child({ props })}
											<a href={facilityVouchersHref} {...props}>
												<span>Vouchers</span>
											</a>
										{/snippet}
									</Sidebar.MenuSubButton>
								</Sidebar.MenuSubItem>
								<Sidebar.MenuSubItem>
									<Sidebar.MenuSubButton isActive={within(bulkUploadHref)}>
										{#snippet child({ props })}
											<a href={bulkUploadHref} {...props}><span>Bulk Upload</span></a>
										{/snippet}
									</Sidebar.MenuSubButton>
								</Sidebar.MenuSubItem>
							</Sidebar.MenuSub>
						</Collapsible.Content>
					</Collapsible.Root>
				</Sidebar.MenuItem>
			</Sidebar.Menu>
		</Sidebar.Group>

		<Sidebar.Group class="mt-auto border-t pt-2">
			<Sidebar.Menu>
				<Sidebar.MenuItem>
					<Sidebar.MenuButton>
						{#snippet child({ props })}
							<a href={facilityHref} {...props}>
								<ChevronLeftIcon />
								<span>Back to facility</span>
							</a>
						{/snippet}
					</Sidebar.MenuButton>
				</Sidebar.MenuItem>
			</Sidebar.Menu>
		</Sidebar.Group>
	</Sidebar.Content>
</Sidebar.Root>

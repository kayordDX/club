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
	import { BookIcon, BuildingIcon, CalendarDaysIcon, ChevronLeftIcon, ChevronRightIcon, CreditCardIcon, StoreIcon } from "@lucide/svelte";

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
	const paymentsHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/payments`));
	const outletHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/outlet`));
	const outletRulesHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/outlet/rules`));
	const facilityAdminHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/facility`));
	const facilityRulesHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/facility/rules`));
	const bulkUploadHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/facility/bulk-upload`));
	const facilityContractsHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/contracts`));
	const facilityVouchersHref: ResolvedPathname = $derived(resolve(`outlet/${slug}/${id}/admin/vouchers`));

	const within = (href: string) => pathname === href || pathname.startsWith(`${href}/`);

	// Auto-expand a section when the active route is inside it; manual toggling still works.
	let outletOpen = $state(false);
	let facilityOpen = $state(false);
	$effect(() => {
		if (within(outletHref)) outletOpen = true;
	});
	$effect(() => {
		if (within(facilityAdminHref) || within(facilityContractsHref) || within(facilityVouchersHref)) facilityOpen = true;
	});
</script>

<Sidebar.Root variant="sidebar">
	<Sidebar.Header class="p-0">
		<div class="border-border bg-card/50 flex h-14 items-center justify-between border-b p-2 backdrop-blur-sm">
			<LogoButton />
		</div>
	</Sidebar.Header>
	<Sidebar.Content class="px-1">
		{#if facilities.length > 1}
			<div class="px-1 pb-2">
				<Select.Root type="single" value={id} onValueChange={(value) => value && switchFacility(value)}>
					<Select.Trigger class="w-full" aria-label="Switch facility">{currentFacilityName}</Select.Trigger>
					<Select.Content>
						{#each facilities as facility (facility.id)}
							<Select.Item value={String(facility.id)} label={facility.name ?? `Facility ${facility.id}`} />
						{/each}
					</Select.Content>
				</Select.Root>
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
					<Sidebar.MenuButton isActive={within(paymentsHref)}>
						{#snippet child({ props })}
							<a href={paymentsHref} {...props}>
								<CreditCardIcon />
								<span>Payments</span>
							</a>
						{/snippet}
					</Sidebar.MenuButton>
				</Sidebar.MenuItem>

				<Sidebar.MenuItem>
					<Collapsible.Root bind:open={outletOpen}>
						<Sidebar.MenuButton isActive={within(outletHref)}>
							{#snippet child({ props })}
								<a href={outletHref} {...props}>
									<StoreIcon />
									<span>Outlet</span>
								</a>
							{/snippet}
						</Sidebar.MenuButton>
						<Collapsible.Trigger>
							{#snippet child({ props })}
								<Sidebar.MenuAction {...props} aria-label="Toggle outlet menu">
									<ChevronRightIcon class={["transition-transform", outletOpen && "rotate-90"]} />
								</Sidebar.MenuAction>
							{/snippet}
						</Collapsible.Trigger>
						<Collapsible.Content>
							<Sidebar.MenuSub>
								<Sidebar.MenuSubItem>
									<Sidebar.MenuSubButton isActive={within(outletRulesHref)}>
										{#snippet child({ props })}
											<a href={outletRulesHref} {...props}>
												<span>Rules</span>
											</a>
										{/snippet}
									</Sidebar.MenuSubButton>
								</Sidebar.MenuSubItem>
							</Sidebar.MenuSub>
						</Collapsible.Content>
					</Collapsible.Root>
				</Sidebar.MenuItem>

				<Sidebar.MenuItem>
					<Collapsible.Root bind:open={facilityOpen}>
						<Sidebar.MenuButton isActive={within(facilityAdminHref)}>
							{#snippet child({ props })}
								<a href={facilityAdminHref} {...props}>
									<BuildingIcon />
									<span>Facility</span>
								</a>
							{/snippet}
						</Sidebar.MenuButton>
						<Collapsible.Trigger>
							{#snippet child({ props })}
								<Sidebar.MenuAction {...props} aria-label="Toggle facility menu">
									<ChevronRightIcon class={["transition-transform", facilityOpen && "rotate-90"]} />
								</Sidebar.MenuAction>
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
								<Sidebar.MenuSubItem>
									<Sidebar.MenuSubButton isActive={within(facilityRulesHref)}>
										{#snippet child({ props })}
											<a href={facilityRulesHref} {...props}>
												<span>Rules</span>
											</a>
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

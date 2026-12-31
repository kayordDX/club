import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page } from "vitest/browser";
import type { ResolvedPathname } from "$app/types";
import type { AdminSlotGetAllResponse } from "#lib/api/index.js";
import AdminSlots from "./admin-slots.svelte";

const onCreateBooking = vi.fn();
const makeSlot = (id: string, resourceName: string | null, overrides: Partial<AdminSlotGetAllResponse> = {}): AdminSlotGetAllResponse => ({
	id,
	resourceName,
	startDatetime: "2026-08-04T09:00:00Z",
	endDatetime: "2026-08-04T10:00:00Z",
	booked: 1,
	total: 4,
	isEnabled: true,
	isAvailable: true,
	bookings: [],
	...overrides,
});
const slots = [makeSlot("court-1", "Court 1"), makeSlot("court-2", "Court 2")];

beforeEach(async () => {
	await page.viewport(1280, 720);
	vi.clearAllMocks();
});

afterEach(async () => {
	await page.viewport(1280, 720);
});

it("renders the admin grid and keeps booking creation attached to the filtered slot", async () => {
	await render(AdminSlots, {
		slots,
		selectedDate: "2026-08-04",
		onCreateBooking,
		bookingHref: (id: number) => `/admin/bookings/${id}` as ResolvedPathname,
	});
	await expect.element(page.getByRole("columnheader", { name: "Court 1", exact: true })).toBeVisible();
	await expect.element(page.getByRole("columnheader", { name: "Court 2", exact: true })).toBeVisible();

	await page.getByRole("button", { name: "Court 2", exact: true }).click();
	await expect.element(page.getByRole("columnheader", { name: "Court 1", exact: true })).not.toBeInTheDocument();
	await page.getByRole("button", { name: /Court 2 at .* 3 of 4 available/ }).click();
	await page.getByRole("button", { name: "Create booking", exact: true }).click();
	expect(onCreateBooking).toHaveBeenCalledWith("court-2", "2026-08-04");
});

it("opens a selected admin cell with its bookings and management links", async () => {
	const bookingSlots = [
		makeSlot("court-1", "Court 1", {
			bookings: [{ bookingId: 42, playerName: "Sam Customer", bookingStatusId: 2, bookingStatusName: "Confirmed" }],
		}),
	];
	await render(AdminSlots, {
		slots: bookingSlots,
		selectedDate: "2026-08-04",
		onCreateBooking,
		bookingHref: (id: number) => `/admin/bookings/${id}` as ResolvedPathname,
	});
	await page.getByRole("button", { name: /Court 1 at .* 3 of 4 available/ }).click();
	await expect.element(page.getByText("Sam Customer", { exact: true })).toBeVisible();
	await expect.element(page.getByRole("link", { name: "Manage booking #42" })).toHaveAttribute("href", "/admin/bookings/42");
});

it("allows switching the admin schedule between grid and cards", async () => {
	await render(AdminSlots, {
		slots,
		selectedDate: "2026-08-04",
		onCreateBooking,
		bookingHref: (id: number) => `/admin/bookings/${id}` as ResolvedPathname,
	});
	await page.getByRole("button", { name: "Cards", exact: true }).click();
	await expect.element(page.getByTestId("availability-grid")).not.toBeInTheDocument();
	await expect.element(page.getByRole("button", { name: "Create booking" }).first()).toBeVisible();
	await page.getByRole("button", { name: "Grid", exact: true }).click();
	await expect.element(page.getByTestId("availability-grid")).toBeVisible();
});

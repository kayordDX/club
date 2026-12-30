import { afterEach, expect, it, vi } from "vitest";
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
	endDatetime: "2026-08-04T09:10:00Z",
	booked: 1,
	total: 4,
	isEnabled: true,
	isAvailable: true,
	bookings: [],
	...overrides,
});
const slots = [makeSlot("court-1", "Court 1"), makeSlot("court-2", "Court 2")];

afterEach(() => vi.clearAllMocks());

it("keeps manager booking creation attached to the filtered slot", async () => {
	await render(AdminSlots, {
		slots,
		selectedDate: "2026-08-04",
		onCreateBooking,
		bookingHref: (id: number) => `/admin/bookings/${id}` as ResolvedPathname,
	});
	await page.getByRole("button", { name: "Court 2", exact: true }).click();
	await page.getByRole("button", { name: "Create booking", exact: true }).click();
	expect(onCreateBooking).toHaveBeenCalledWith("court-2", "2026-08-04");
});

import { describe, expect, it, vi } from "vitest";

import { getBookingPayUrl, getBookingRebookUrl } from "./payUrl";

const path = {
	bookingId: 1,
	outletId: 2,
	outletSlug: "ruimsig",
	outletName: "Ruimsig",
	facilityId: 7,
	facilityName: "Course",
	slotId: "slot-456",
	slotStartDatetime: "2026-08-01T09:15:00+02:00",
} as const;

describe("booking pay url", () => {
	it("builds the pay page url with date, slot and player count params", () => {
		expect(getBookingPayUrl(1, path, 3)).toBe("/outlet/ruimsig/7/booking/1/pay?date=2026-08-01&slotId=slot-456&slotCount=3");
	});

	it("omits the player count when unknown", () => {
		expect(getBookingPayUrl(1, path, 0)).toBe("/outlet/ruimsig/7/booking/1/pay?date=2026-08-01&slotId=slot-456");
	});

	it("builds a facility rebook path for future dates and omits past dates", () => {
		vi.useFakeTimers();
		vi.setSystemTime(new Date("2026-08-01T10:00:00Z"));
		expect(getBookingRebookUrl(path)).toBe("/outlet/ruimsig/7?date=2026-08-01");
		vi.setSystemTime(new Date("2026-08-02T10:00:00Z"));
		expect(getBookingRebookUrl(path)).toBe("/outlet/ruimsig/7");
		vi.useRealTimers();
	});

	it("falls back to bookings when the path is unavailable", () => {
		expect(getBookingPayUrl(1, {}, 1)).toBe("/bookings/1");
		expect(getBookingRebookUrl({})).toBe("/bookings");
	});
});

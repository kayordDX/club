import { describe, expect, it } from "vitest";

import { sortingToQueryKitSorts, buildAdminBookingFilters, buildBookingFilters } from "./querykit";
import type { SortingState } from "@tanstack/svelte-table";

describe("sortingToQueryKitSorts", () => {
	it("returns undefined for an empty sorting state", () => {
		expect(sortingToQueryKitSorts([])).toBeUndefined();
	});

	it("encodes a single ascending sort without a prefix", () => {
		expect(sortingToQueryKitSorts([{ id: "slotStartDatetime", desc: false }])).toBe("slotStartDatetime");
	});

	it("prefixes descending sorts with a dash", () => {
		expect(sortingToQueryKitSorts([{ id: "slotStartDatetime", desc: true }])).toBe("-slotStartDatetime");
	});

	it("joins multiple sorts with commas", () => {
		const sorting: SortingState = [
			{ id: "slotStartDatetime", desc: true },
			{ id: "id", desc: false },
		];
		expect(sortingToQueryKitSorts(sorting)).toBe("-slotStartDatetime,id");
	});
});

describe("buildBookingFilters", () => {
	it("returns undefined when nothing is supplied", () => {
		expect(buildBookingFilters({})).toBeUndefined();
	});

	it("builds a status filter", () => {
		expect(buildBookingFilters({ status: 4 })).toBe("bookingStatusId == 4");
	});

	it("builds an exact booking id filter for a whole number", () => {
		expect(buildBookingFilters({ search: "123" })).toBe("id == 123");
	});

	it("ignores non-numeric search text", () => {
		expect(buildBookingFilters({ search: "abc" })).toBeUndefined();
	});

	it("ignores partial numeric search text", () => {
		expect(buildBookingFilters({ search: "12a" })).toBeUndefined();
	});

	it("combines status and id with AND", () => {
		expect(buildBookingFilters({ status: 2, search: "5" })).toBe("bookingStatusId == 2 && id == 5");
	});
});

describe("buildAdminBookingFilters", () => {
	it("builds customer, resource, payment and date range filters", () => {
		expect(
			buildAdminBookingFilters({
				status: 1,
				bookingSearch: "42",
				customerSearch: "jane",
				paymentState: "partial",
				resource: "Court 3",
				dateFrom: "2026-08-01",
				dateTo: "2026-08-02",
			})
		).toBe(
			'bookingStatusId == 1 && id == 42 && (customerName, customerEmail, customerPhone) @=* "jane" && isPaid == false && amountPaid > 0 && resourceName @=* "Court 3" && slotStartDatetime >= "2026-08-01T00:00:00.000Z" && slotStartDatetime < "2026-08-03T00:00:00.000Z"'
		);
	});

	it("supports paid and unpaid payment states", () => {
		expect(buildAdminBookingFilters({ paymentState: "paid" })).toBe("isPaid == true");
		expect(buildAdminBookingFilters({ paymentState: "unpaid" })).toBe("isPaid == false && amountPaid == 0");
		expect(buildAdminBookingFilters({ paymentState: "all" })).toBeUndefined();
	});

	it("escapes quotes and ignores invalid date filters", () => {
		expect(buildAdminBookingFilters({ customerSearch: 'ja"ne', dateFrom: "bad", dateTo: "bad" })).toBe(
			'(customerName, customerEmail, customerPhone) @=* "ja ne"'
		);
	});
});

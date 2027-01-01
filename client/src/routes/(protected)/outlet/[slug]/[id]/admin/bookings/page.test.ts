import { render } from "svelte/server";
import { beforeEach, describe, expect, it, vi } from "vitest";
import BookingsPage from "./+page.svelte";

const mocks = vi.hoisted(() => ({
	searchParams: {
		status: "all",
		booking: "",
		customer: "",
		payment: "all",
		resource: "",
		from: "",
		to: "",
	},
}));

vi.mock("$app/env", () => ({ browser: false }));
vi.mock("$app/state", () => ({
	page: { params: { slug: "ruimsig-country-club", id: "1" }, url: new URL("http://localhost/outlet/ruimsig/1/admin/bookings") },
}));
vi.mock("$app/paths", () => ({ resolve: (path: string) => path }));
vi.mock("runed/kit", () => ({
	createSearchParamsSchema: () => ({}),
	useSearchParams: () => mocks.searchParams,
}));
vi.mock("#lib/api/remote/admin.remote.js", () => ({ adminBookingGetAll: vi.fn() }));
vi.mock("@tanstack/svelte-query", () => ({
	createQuery: vi.fn((options: () => unknown) => {
		// Query options are evaluated during SSR even when the query is disabled.
		options();
		return { data: undefined, isFetching: false, isError: false };
	}),
}));

import { createQuery } from "@tanstack/svelte-query";
import { adminBookingGetAll } from "#lib/api/remote/admin.remote.js";

beforeEach(() => {
	mocks.searchParams = {
		status: "all",
		booking: "",
		customer: "",
		payment: "all",
		resource: "",
		from: "",
		to: "",
	};
});

describe("admin bookings SSR", () => {
	it("initializes pagination and sorting before evaluating query options", () => {
		const { body } = render(BookingsPage);

		expect(body).toContain("Bookings");
		expect(vi.mocked(createQuery).mock.results.at(-1)?.type).toBe("return");
		const options = vi.mocked(createQuery).mock.calls.at(-1)?.[0];
		expect(typeof options === "function" ? options() : undefined).toMatchObject({
			queryKey: ["admin-bookings", 1, { page: 1, pageSize: 10, sorts: "-slotStartDatetime" }],
			enabled: false,
		});
		expect(adminBookingGetAll).not.toHaveBeenCalled();
	});

	it("maps persisted URL filters into the QueryKit filter expression", () => {
		mocks.searchParams = {
			status: "1",
			booking: "42",
			customer: "jane",
			payment: "partial",
			resource: "Court 3",
			from: "2026-08-01",
			to: "2026-08-02",
		};
		const { body } = render(BookingsPage);
		expect(body).toContain("Bookings");

		const options = vi.mocked(createQuery).mock.calls.at(-1)?.[0];
		expect(typeof options === "function" ? options() : undefined).toMatchObject({
			queryKey: [
				"admin-bookings",
				1,
				{
					page: 1,
					pageSize: 10,
					sorts: "-slotStartDatetime",
					filters:
						'bookingStatusId == 1 && id == 42 && (customerName, customerEmail, customerPhone) @=* "jane" && isPaid == false && amountPaid > 0 && resourceName @=* "Court 3" && slotStartDatetime >= "2026-08-01T00:00:00.000Z" && slotStartDatetime < "2026-08-03T00:00:00.000Z"',
				},
			],
			enabled: false,
		});
	});
});

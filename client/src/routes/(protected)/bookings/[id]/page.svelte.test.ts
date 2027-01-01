import { beforeEach, expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page } from "vitest/browser";
import { BookingStatusEnum, type BookingDTO, type BookingPathDTO } from "#lib/api/index.js";
import BookingDetailPage from "./+page.svelte";

const mocks = vi.hoisted(() => ({
	booking: null as BookingDTO | null,
	path: null as BookingPathDTO | null,
}));

vi.mock("$app/env", () => ({ browser: false }));
vi.mock("$app/state", () => ({ page: { params: { id: "42" } } }));
vi.mock("$app/paths", () => ({ resolve: (path: string) => `/${path.replace("/(protected)/", "")}` }));
vi.mock("@tanstack/svelte-query", () => ({
	createQuery: () => ({ data: undefined, isPending: false, isError: false, refetch: vi.fn() }),
}));
vi.mock("#lib/api/remote/booking.remote.js", () => ({
	bookingGet: async () => mocks.booking,
	bookingGetPath: async () => mocks.path,
}));
vi.mock("#lib/api/remote/payment.remote.js", () => ({ paymentGetBooking: vi.fn() }));

const baseBooking: BookingDTO = {
	id: 42,
	bookingStatusId: BookingStatusEnum.Pending,
	bookingStatus: { id: 1, name: "Pending" },
	bookingStatusDate: "2026-08-01T10:00:00Z",
	expiresAt: new Date(Date.now() + 10 * 60_000).toISOString(),
	isPaid: false,
	amountPaid: 0,
	amountOutstanding: 120,
	slotContractBookings: [
		{
			id: 1,
			slotContractId: 1,
			bookingId: 42,
			name: "Casey Customer",
			slotContract: {
				id: 1,
				slotId: "slot-1",
				contractId: 1,
				contractName: "Visitor",
				price: 120,
				canPayLater: false,
				slot: { id: "slot-1", maxBookings: 4, startDatetime: "2026-08-04T09:00:00Z", endDatetime: "2026-08-04T10:00:00Z" },
			},
		},
	],
	extraBookings: [],
};

const basePath: BookingPathDTO = {
	bookingId: 42,
	outletId: 1,
	outletSlug: "club",
	outletName: "Club",
	facilityId: 7,
	facilityName: "Center Court",
	slotId: "slot-1",
	slotStartDatetime: "2026-08-04T09:00:00Z",
};

beforeEach(() => {
	mocks.booking = baseBooking;
	mocks.path = basePath;
});

it("shows a pay now action and expiry countdown for a pending unpaid booking detail", async () => {
	render(BookingDetailPage);

	await expect.element(page.getByText("Expires in")).toBeVisible();
	await expect
		.element(page.getByRole("link", { name: "Pay now", exact: true }))
		.toHaveAttribute("href", "/outlet/club/7/booking/42/pay?date=2026-08-04&slotId=slot-1&slotCount=1");
	await expect.element(page.getByText("Golfers", { exact: true })).toBeVisible();
});

it("shows a rebook path for an expired booking detail", async () => {
	mocks.booking = {
		...baseBooking,
		bookingStatusId: BookingStatusEnum.Expired,
		bookingStatus: { id: 4, name: "Expired" },
	};
	mocks.path = { ...basePath, slotStartDatetime: "2099-08-04T09:00:00Z" };
	render(BookingDetailPage);

	await expect.element(page.getByRole("link", { name: "Book again", exact: true })).toHaveAttribute("href", "/outlet/club/7?date=2099-08-04");
	await expect.element(page.getByRole("link", { name: "Pay now", exact: true })).not.toBeInTheDocument();
});

it("falls back to bookings instead of home when an expired booking has no path", async () => {
	mocks.booking = {
		...baseBooking,
		bookingStatusId: BookingStatusEnum.Expired,
		bookingStatus: { id: 4, name: "Expired" },
	};
	mocks.path = null as unknown as BookingPathDTO;
	render(BookingDetailPage);

	await expect.element(page.getByRole("link", { name: "Book again", exact: true })).toHaveAttribute("href", "/bookings");
});

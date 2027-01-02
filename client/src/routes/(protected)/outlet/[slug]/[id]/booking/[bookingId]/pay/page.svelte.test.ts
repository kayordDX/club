import { beforeEach, expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page } from "vitest/browser";
import { BookingStatusEnum, type BookingDTO, type BookingPathDTO, type BookingPaymentDTO } from "#lib/api/index.js";
import PaymentPage from "./page-harness.svelte";
import { remoteQuery } from "#lib/components/testing/test-utils.js";

const mocks = vi.hoisted(() => ({
	booking: undefined as BookingDTO | undefined,
	balance: undefined as BookingPaymentDTO | undefined,
	updateStatus: vi.fn(),
	goto: vi.fn(),
	toast: vi.fn(),
}));

const path: BookingPathDTO = {
	bookingId: 123,
	outletId: 1,
	outletSlug: "club",
	outletName: "Riverside Club",
	facilityId: 7,
	facilityName: "Centre Court",
	slotId: "slot-9",
	slotStartDatetime: "2026-08-04T09:00:00Z",
};

function remote<T>(value: T) {
	return remoteQuery(value);
}

vi.mock("$app/env", () => ({ browser: true, dev: true, building: false, version: "test" }));
vi.mock("$app/navigation", () => ({ goto: mocks.goto }));
vi.mock("$app/state", () => ({
	page: {
		params: { slug: "club", id: "7", bookingId: "123" },
		url: new URL("http://localhost/outlet/club/7/booking/123/pay"),
	},
}));
vi.mock("$app/paths", () => ({
	resolve: (to: string) => {
		const cleaned = to.replace("/(protected)/", "");
		return cleaned.startsWith("/") ? cleaned : `/${cleaned}`;
	},
}));
vi.mock("svelte-sonner", () => ({ toast: { info: mocks.toast } }));
vi.mock("#lib/api/remote/booking.remote.js", () => ({
	bookingGet: () => remote(mocks.booking),
	bookingGetPath: () => remote(path),
	bookingUpdateStatus: mocks.updateStatus,
}));
vi.mock("#lib/api/remote/facility.remote.js", () => ({ facilityPaymentMethods: () => remote([]) }));
vi.mock("#lib/api/remote/payment.remote.js", () => ({
	paymentGetBooking: () => remote(mocks.balance),
	paymentVouchers: () => remote([]),
	paymentInitiate: vi.fn(),
	paymentVoucher: vi.fn(),
}));

beforeEach(() => {
	vi.clearAllMocks();
	mocks.booking = {
		id: 123,
		bookingStatusId: BookingStatusEnum.Pending,
		bookingStatus: { id: 1, name: "Pending" },
		bookingStatusDate: "2026-08-01T10:00:00Z",
		expiresAt: new Date(Date.now() + 15 * 60_000).toISOString(),
		isPaid: false,
		amountPaid: 0,
		amountOutstanding: 100,
		user: { firstName: "Casey", lastName: "Customer" },
		slotContractBookings: [
			{
				id: 9,
				slotContractId: 1,
				bookingId: 123,
				name: "Casey Customer",
				slotContract: {
					id: 1,
					slotId: "slot-9",
					contractId: 1,
					contractName: "Visitor",
					price: 100,
					canPayLater: false,
					slot: { id: "slot-9", maxBookings: 4, startDatetime: "2026-08-04T09:00:00Z", endDatetime: "2026-08-04T10:00:00Z" },
				},
			},
		],
		extraBookings: [],
	};
	mocks.balance = { bookingId: 123, amountPaid: 0, amountOutstanding: 100, amountAvailable: 100, isPaid: false, payments: [] };
	mocks.updateStatus.mockResolvedValue(undefined);
	mocks.goto.mockResolvedValue(undefined);
});

it("requires confirmation before cancelling a booking and returns to the basket after cancelling", async () => {
	render(PaymentPage);

	const cancelButton = page.getByRole("button", { name: "Cancel booking", exact: true });
	await expect.element(cancelButton).toBeVisible();
	await cancelButton.click();
	await expect.element(page.getByRole("alertdialog").getByText("Cancel this booking?")).toBeVisible();
	expect(mocks.updateStatus).not.toHaveBeenCalled();

	await page.getByRole("button", { name: "Keep booking", exact: true }).click();
	await expect.element(page.getByRole("alertdialog")).not.toBeInTheDocument();
	expect(mocks.updateStatus).not.toHaveBeenCalled();

	await cancelButton.click();
	await page.getByRole("alertdialog").getByRole("button", { name: "Cancel booking", exact: true }).click();
	await vi.waitFor(() => expect(mocks.updateStatus).toHaveBeenCalledExactlyOnceWith({ bookingId: 123, status: BookingStatusEnum.Cancelled }));
	expect(mocks.goto).toHaveBeenCalledExactlyOnceWith("/outlet/club/7/slot/slot-9?date=2026-08-04&slotCount=1");
});

it("keeps the confirmation open with an inline error when cancellation fails", async () => {
	mocks.updateStatus.mockRejectedValue(new Error("Offline"));
	render(PaymentPage);

	await page.getByRole("button", { name: "Cancel booking", exact: true }).click();
	await page.getByRole("alertdialog").getByRole("button", { name: "Cancel booking", exact: true }).click();

	await expect.element(page.getByRole("alertdialog").getByText("We couldn't cancel this booking. Please try again.")).toBeVisible();
	await expect.element(page.getByRole("alertdialog").getByRole("button", { name: "Cancel booking", exact: true })).toBeEnabled();
	expect(mocks.goto).not.toHaveBeenCalled();
});

it("offers a view booking link after the booking is confirmed and paid", async () => {
	mocks.booking = {
		...mocks.booking!,
		bookingStatusId: BookingStatusEnum.Confirmed,
		bookingStatus: { id: 2, name: "Confirmed" },
		isPaid: true,
		amountPaid: 100,
		amountOutstanding: 0,
	};
	mocks.balance = { bookingId: 123, amountPaid: 100, amountOutstanding: 0, amountAvailable: 0, isPaid: true, payments: [] };
	render(PaymentPage);

	await expect.element(page.getByText("Your booking is confirmed.", { exact: true })).toBeVisible();
	await expect.element(page.getByRole("button", { name: "Cancel booking", exact: true })).not.toBeInTheDocument();
	await expect.element(page.getByRole("link", { name: "View booking", exact: true })).toHaveAttribute("href", "/bookings/123");
});

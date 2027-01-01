import { beforeEach, expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page } from "vitest/browser";
import { BookingStatusEnum, type BookingSummaryDTO, type PaginatedListOfBookingSummaryDTO } from "#lib/api/index.js";
import BookingsPage from "./+page.svelte";

const mocks = vi.hoisted(() => ({
	bookingGetUser: vi.fn(),
}));

vi.mock("$app/paths", () => ({
	resolve: (path: string, params?: Record<string, string>) => {
		const cleaned = path.replace(/\/(protected)/, "").replace(/\[([^\]]+)\]/g, (_, key: string) => params?.[key] ?? key);
		return cleaned.startsWith("/") ? cleaned : `/${cleaned}`;
	},
}));

vi.mock("#lib/api/remote/booking.remote.js", () => ({
	bookingGetUser: mocks.bookingGetUser,
}));

const makeBooking = (id: number, overrides: Partial<BookingSummaryDTO> = {}): BookingSummaryDTO => ({
	id,
	bookingStatusId: BookingStatusEnum.Confirmed,
	bookingStatusName: "Confirmed",
	bookingStatusDate: "2026-08-01T10:00:00Z",
	outletName: "Riverside Padel Club",
	outletSlug: "riverside",
	facilityId: 7,
	facilityName: "Centre Court",
	resourceName: "Court 3",
	slotId: "slot-42",
	playerNames: ["Jane Smith", "John Doe", "Alex Naidoo"],
	slotStartDatetime: "2026-08-04T09:00:00Z",
	slotEndDatetime: "2026-08-04T10:00:00Z",
	playerCount: 3,
	amountOutstanding: 120,
	amountPaid: 0,
	isPaid: false,
	expiresAt: new Date(Date.now() + 10 * 60_000).toISOString(),
	...overrides,
});

const pageOf = (items: BookingSummaryDTO[], overrides: Partial<PaginatedListOfBookingSummaryDTO> = {}): PaginatedListOfBookingSummaryDTO => ({
	items,
	pageNumber: 1,
	totalPages: 1,
	totalCount: items.length,
	hasPreviousPage: false,
	hasNextPage: false,
	...overrides,
});

beforeEach(() => {
	vi.clearAllMocks();
	mocks.bookingGetUser.mockResolvedValue(pageOf([makeBooking(42)]));
});

it("shows upcoming bookings as rich cards with club, court, players and amount due", async () => {
	render(BookingsPage);

	await expect.element(page.getByText("Riverside Padel Club", { exact: true })).toBeVisible();
	await expect.element(page.getByText("Centre Court", { exact: true })).toBeVisible();
	await expect.element(page.getByText("Court 3", { exact: true })).toBeVisible();
	await expect.element(page.getByText("Confirmed", { exact: true })).toBeVisible();
	await expect.element(page.getByText("Jane Smith, John Doe, Alex Naidoo", { exact: true })).toBeVisible();
	await expect.element(page.getByTestId("booking-card-42").getByText("R 120,00")).toBeVisible();
	await expect.element(page.getByRole("link", { name: "View booking #42" })).toHaveAttribute("href", "/bookings/42");
	await expect.element(page.getByRole("link", { name: "Edit booking #42" })).not.toBeInTheDocument();

	expect(mocks.bookingGetUser).toHaveBeenCalledWith(
		expect.objectContaining({
			scope: "upcoming",
			sorts: "slotStartDatetime",
			page: 1,
			pageSize: 10,
		})
	);
});

it("shows pending edit action and switches to past bookings with newest first", async () => {
	mocks.bookingGetUser.mockImplementation((params: { scope?: string }) =>
		Promise.resolve(
			pageOf([
				makeBooking(params.scope === "past" ? 7 : 9, {
					bookingStatusId: params.scope === "past" ? BookingStatusEnum.Cancelled : BookingStatusEnum.Pending,
					bookingStatusName: params.scope === "past" ? "Cancelled" : "Pending",
				}),
			])
		)
	);
	render(BookingsPage);

	await expect.element(page.getByRole("link", { name: "Edit booking #9" })).toHaveAttribute("href", "/bookings/9/edit");
	await page.getByRole("tab", { name: "Past", exact: true }).click();

	await expect.element(page.getByTestId("booking-card-7")).toBeVisible();
	expect(mocks.bookingGetUser).toHaveBeenLastCalledWith(
		expect.objectContaining({
			scope: "past",
			sorts: "-slotStartDatetime",
		})
	);
	await expect.element(page.getByRole("link", { name: "Edit booking #7" })).not.toBeInTheDocument();
});

it("offers direct payment for pending unpaid bookings and a rebook path for expired bookings", async () => {
	mocks.bookingGetUser.mockResolvedValue(
		pageOf([
			makeBooking(10, {
				bookingStatusId: BookingStatusEnum.Pending,
				bookingStatusName: "Pending",
				amountPaid: 50,
				amountOutstanding: 70,
				isPaid: false,
			}),
			makeBooking(11, {
				bookingStatusId: BookingStatusEnum.Expired,
				bookingStatusName: "Expired",
				slotStartDatetime: "2099-08-04T09:00:00Z",
				slotEndDatetime: "2099-08-04T10:00:00Z",
			}),
		])
	);
	render(BookingsPage);

	await expect.element(page.getByTestId("booking-card-10").getByText("Expires in")).toBeVisible();
	const payLink = page.getByRole("link", { name: "Complete payment for booking #10" });
	await expect.element(payLink).toHaveAttribute("href", "/outlet/riverside/7/booking/10/pay?date=2026-08-04&slotId=slot-42&slotCount=3");
	await expect.element(page.getByRole("link", { name: "Book again for booking #11" })).toHaveAttribute("href", "/outlet/riverside/7?date=2099-08-04");
});

it("shows an empty state for a customer without upcoming bookings", async () => {
	mocks.bookingGetUser.mockResolvedValue(pageOf([]));
	render(BookingsPage);

	await expect.element(page.getByText("No upcoming bookings", { exact: true })).toBeVisible();
	await expect.element(page.getByRole("link", { name: "Find a court" }).first()).toBeVisible();
});

it("filters by booking number and status, resetting to the first page", async () => {
	mocks.bookingGetUser.mockResolvedValue(pageOf([makeBooking(42)], { pageNumber: 2, totalPages: 2, totalCount: 12, hasPreviousPage: true, hasNextPage: true }));
	render(BookingsPage);

	await expect.element(page.getByRole("button", { name: "Next" })).toBeVisible();
	await page.getByLabelText("Search booking number").fill("42");
	await expect.poll(() => mocks.bookingGetUser.mock.calls.at(-1)?.[0]).toMatchObject({ page: 1, filters: "id == 42" });

	await page.getByRole("combobox", { name: "Filter by status" }).click();
	await page.getByRole("option", { name: "Confirmed", exact: true }).click();
	await expect.poll(() => mocks.bookingGetUser.mock.calls.at(-1)?.[0]).toMatchObject({ page: 1, filters: "bookingStatusId == 2 && id == 42" });
});

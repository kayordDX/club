import { beforeEach, expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page } from "vitest/browser";
import { BookingStatusEnum, type AdminBookingDTO } from "#lib/api/index.js";
import AdminBookingsPage from "./+page.svelte";

const booking: AdminBookingDTO = {
	id: 42,
	bookingStatusId: BookingStatusEnum.Confirmed,
	bookingStatusName: "Confirmed",
	bookingStatusDate: "2026-08-01T10:00:00Z",
	slotStartDatetime: "2026-08-04T09:00:00Z",
	slotEndDatetime: "2026-08-04T10:00:00Z",
	customerName: "Jane Smith",
	customerEmail: "jane@example.test",
	customerPhone: "0821234567",
	resourceName: "Court 3",
	facilityName: "Centre Court",
	playerCount: 2,
	extraCount: 0,
	isPaid: false,
	amountPaid: 0,
	amountOutstanding: 120,
	expiresAt: "2026-08-04T10:15:00Z",
};

vi.mock("$app/env", () => ({ browser: true }));
vi.mock("$app/state", () => ({
	page: { params: { slug: "club", id: "7" }, url: new URL("http://localhost/outlet/club/7/admin/bookings") },
}));
vi.mock("$app/paths", () => ({ resolve: (path: string) => `/${path.replace("/(protected)/", "")}` }));
vi.mock("runed/kit", () => ({
	createSearchParamsSchema: () => ({}),
	useSearchParams: () => ({
		status: "all",
		booking: "",
		customer: "",
		payment: "all",
		resource: "",
		from: "",
		to: "",
	}),
}));
vi.mock("@tanstack/svelte-query", () => ({
	createQuery: () => ({
		data: { items: [booking], totalCount: 1, totalPages: 1, hasPreviousPage: false, hasNextPage: false, pageNumber: 1 },
		isFetching: false,
		isError: false,
		refetch: vi.fn(),
	}),
}));
vi.mock("#lib/api/remote/admin.remote.js", () => ({ adminBookingGetAll: vi.fn() }));

beforeEach(() => {
	vi.clearAllMocks();
});

it("uses responsive booking cards on small screens instead of the admin table", async () => {
	await page.viewport(390, 844);
	render(AdminBookingsPage);

	await expect.element(page.getByTestId("admin-booking-card-42")).toBeVisible();
	await expect.element(page.getByText("Booking #42", { exact: true })).toBeVisible();
	await expect.element(page.getByText("Jane Smith", { exact: true })).toBeVisible();
	await expect.element(page.getByText("Court 3", { exact: true })).toBeVisible();
	await expect.element(page.getByText("R 120,00", { exact: true })).toBeVisible();
	await expect.element(page.getByRole("link", { name: "Manage mobile booking #42" })).toBeVisible();
	await expect.element(page.getByRole("table")).not.toBeInTheDocument();
	await page.viewport(1280, 720);
});

it("keeps the desktop admin bookings table on larger screens", async () => {
	await page.viewport(1280, 720);
	render(AdminBookingsPage);

	await expect.element(page.getByRole("table")).toBeVisible();
	await expect.element(page.getByRole("link", { name: "Manage booking #42" })).toBeVisible();
	await expect.element(page.getByTestId("admin-booking-card-42")).not.toBeInTheDocument();
});

import { expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page } from "vitest/browser";
import SlotBookingPage from "./+page.svelte";
import { bookingCreate } from "#lib/api/remote/booking.remote.js";

const bookingCreateMock = bookingCreate as unknown as { mockRejectedValue: (_value: unknown) => void };

vi.mock("$app/state", () => ({
	page: {
		params: { slug: "club", id: "7", slot: "slot-1" },
		url: new URL("http://localhost/outlet/club/7/slot/slot-1?date=2026-08-02&slotCount=1"),
	},
}));
vi.mock("$app/paths", () => ({ resolve: (path: string) => `/${path.replace("/(protected)/", "")}` }));
vi.mock("$app/navigation", () => ({ goto: vi.fn() }));
vi.mock("#lib/auth.js", () => ({
	useUser: () => ({ sub: "self", name: "Casey Customer", email: "casey@example.test", phone_number: "0821234567" }),
}));
vi.mock("#lib/api/remote/booking.remote.js", () => ({ bookingCreate: vi.fn() }));
vi.mock("#lib/api/remote/slot.remote.js", () => ({
	slotGetContracts: vi.fn().mockResolvedValue([{ id: 31, contractName: "Visitor", description: "18 Holes", price: 100 }]),
	slotSearchPlayer: vi.fn(),
	slotGetAll: vi.fn().mockResolvedValue([
		{
			id: "slot-1",
			resourceName: "Court A",
			startDatetime: "2026-08-02T10:00:00Z",
			endDatetime: "2026-08-02T11:00:00Z",
			total: 4,
			booked: 1,
			isAvailable: true,
			isEnabled: true,
			playerNames: [],
		},
	]),
}));
vi.mock("#lib/api/remote/extra.remote.js", () => ({ extraGetFacility: vi.fn().mockResolvedValue([]) }));

it("shows the server booking error on the customer create form and keeps entered details", async () => {
	bookingCreateMock.mockRejectedValue({ status: 400, body: { status: 400, message: "No places remaining for this tee time" } });
	render(SlotBookingPage);

	await expect.element(page.getByLabelText("Name")).toHaveValue("Casey Customer");
	await page.getByRole("button", { name: "Book", exact: true }).click();

	await expect.element(page.getByText("Booking not created", { exact: true })).toBeVisible();
	await expect.element(page.getByText("No places remaining for this tee time", { exact: true })).toBeVisible();
	await expect.element(page.getByLabelText("Name")).toHaveValue("Casey Customer");
});

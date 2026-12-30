import { expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page as browserPage } from "vitest/browser";
import type { ResolvedPathname } from "$app/types";
import CustomerBookingForm from "./CustomerBookingForm.svelte";

vi.mock("#lib/auth.js", () => ({
	useUser: () => ({ name: "Casey Customer", email: "casey@example.test", phone_number: "0821234567" }),
}));
vi.mock("#lib/api/remote/slot.remote.js", () => ({
	slotGetContracts: vi.fn().mockResolvedValue([{ id: 31, contractName: "Visitor", description: "Standard", price: 100 }]),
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

it("prefills the booking owner and shows the customer checkout copy", async () => {
	render(CustomerBookingForm, {
		title: "Confirm booking",
		description: "Customer checkout",
		submitLabel: "Book",
		isSubmitting: false,
		backHref: "/outlet/test/1" as ResolvedPathname,
		backLabel: "Back to slots",
		slotId: "slot-1",
		facilityId: 1,
		date: "2026-08-02",
		dateLabel: "2026-08-02",
		initialPlayers: [{ name: "", cellNo: "", email: "", contractId: "" }],
		initialExtras: [],
		onSubmit: vi.fn(),
	});

	await expect.element(browserPage.getByLabelText("Name")).toHaveValue("Casey Customer");
	await expect.element(browserPage.getByLabelText("Cell No")).toHaveValue("0821234567");
	await expect.element(browserPage.getByLabelText("Email")).toHaveValue("casey@example.test");
	await expect.element(browserPage.getByText("After creating this booking you can pay online or redeem vouchers.", { exact: false })).toBeVisible();
});

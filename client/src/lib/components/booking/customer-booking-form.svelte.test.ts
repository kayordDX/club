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

it("prefills the booking owner, shows clear rates, and uses customer terminology and input types", async () => {
	render(CustomerBookingForm, {
		title: "Confirm booking",
		description: "Customer checkout",
		submitLabel: "Book",
		isSubmitting: false,
		backHref: "/outlet/test/1" as ResolvedPathname,
		backLabel: "Back to tee times",
		slotId: "slot-1",
		facilityId: 1,
		date: "2026-08-02",
		dateLabel: "02 Aug 2026",
		initialPlayers: [{ name: "", cellNo: "", email: "", contractId: "" }],
		initialExtras: [],
		onSubmit: vi.fn(),
	});

	await expect.element(browserPage.getByLabelText("Name")).toHaveValue("Casey Customer");
	await expect.element(browserPage.getByLabelText("Cell No")).toHaveValue("0821234567");
	await expect.element(browserPage.getByLabelText("Email")).toHaveValue("casey@example.test");
	await expect.element(browserPage.getByLabelText("Name")).toHaveAttribute("autocomplete", "name");
	const cell = browserPage.getByLabelText("Cell No");
	await expect.element(cell).toHaveAttribute("type", "tel");
	await expect.element(cell).toHaveAttribute("inputmode", "tel");
	await expect.element(cell).toHaveAttribute("autocomplete", "tel");
	await expect.element(browserPage.getByLabelText("Email")).toHaveAttribute("type", "email");
	await expect.element(browserPage.getByRole("heading", { name: "Golfers", exact: true })).toBeVisible();
	await expect.element(browserPage.getByText(/Visitor · Standard/)).toBeVisible();
	await expect.element(browserPage.getByText("Your places are held temporarily while payment is pending", { exact: false })).toBeVisible();
	await expect.element(browserPage.getByText("Contract", { exact: true })).not.toBeInTheDocument();
});

it("keeps server create errors visible on the form", async () => {
	render(CustomerBookingForm, {
		title: "Confirm booking",
		description: "Customer checkout",
		submitLabel: "Book",
		isSubmitting: false,
		submitError: "No places remaining for this tee time",
		backHref: "/outlet/test/1" as ResolvedPathname,
		backLabel: "Back to tee times",
		slotId: "slot-1",
		facilityId: 1,
		date: "2026-08-02",
		dateLabel: "02 Aug 2026",
		initialPlayers: [{ name: "", cellNo: "", email: "", contractId: "" }],
		initialExtras: [],
		onSubmit: vi.fn(),
	});

	await expect.element(browserPage.getByText("Booking not created", { exact: true })).toBeVisible();
	await expect.element(browserPage.getByText("No places remaining for this tee time", { exact: true })).toBeVisible();
});

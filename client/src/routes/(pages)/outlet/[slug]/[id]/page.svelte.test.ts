import { beforeEach, expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page as browserPage } from "vitest/browser";
import FacilityPage from "./+page.svelte";

const mocks = vi.hoisted(() => ({
	goto: vi.fn(),
	available: vi.fn(),
	refresh: vi.fn(),
	error: vi.fn(),
	slotGetAll: vi.fn(),
	adminSlotGetAll: vi.fn(),
}));

vi.mock("$app/state", () => ({ page: { params: { slug: "club", id: "7" } } }));
vi.mock("$app/navigation", () => ({ goto: mocks.goto, afterNavigate: vi.fn() }));
vi.mock("$app/paths", () => ({
	resolve: (path: string, params?: Record<string, string>) =>
		path.replace("/(protected)", "").replace(/\[([^\]]+)\]/g, (_, key: string) => params?.[key] ?? key),
	assets: "",
	base: "",
	asset: (path: string) => path,
}));
vi.mock("runed/kit", () => ({
	createSearchParamsSchema: () => ({}),
	useSearchParams: () => ({ date: "2026-08-02" }),
}));
vi.mock("#lib/auth", () => ({ useUser: () => ({ name: "Signed-in user" }) }));
vi.mock("svelte-sonner", () => ({ toast: { error: mocks.error } }));
vi.mock("#lib/api/remote/admin.remote.js", () => ({
	adminSlotGetAll: mocks.adminSlotGetAll,
}));
vi.mock("#lib/api/remote/slot.remote.js", () => ({
	slotAvailable: mocks.available,
	slotGetContracts: vi
		.fn()
		.mockResolvedValue([{ id: 1, slotId: "slot-1", contractId: 1, contractName: "Public", price: 500, canPayLater: false, description: "18 Holes" }]),
	slotSearchPlayer: vi.fn(),
	slotGetAll: mocks.slotGetAll,
}));

beforeEach(async () => {
	await browserPage.viewport(1280, 720);
	vi.clearAllMocks();
	mocks.available.mockResolvedValue(true);
	mocks.refresh.mockResolvedValue(undefined);
	mocks.slotGetAll.mockReturnValue(
		Object.assign(
			Promise.resolve([
				{
					id: "slot-1",
					resourceName: "Court A",
					startDatetime: "2026-08-02T10:00:00Z",
					endDatetime: "2026-08-02T11:00:00Z",
					total: 4,
					booked: 1,
					isAvailable: true,
					isEnabled: true,
					playerNames: ["Jane Smith", "John Doe"],
				},
			]),
			{ loading: false, refresh: mocks.refresh }
		)
	);
});

it("always shows the customer availability grid and booking experience, even to facility managers", async () => {
	render(FacilityPage);
	await expect.element(browserPage.getByRole("button", { name: /Court A at .* 3 of 4 places available/ })).toBeVisible();
	await expect.element(browserPage.getByRole("button", { name: "Book", exact: true })).not.toBeInTheDocument();
	await browserPage.getByRole("button", { name: /Court A at .* 3 of 4 places available/ }).click();
	await expect.element(browserPage.getByText("Jane Smith, John Doe")).toBeVisible();
	await expect.element(browserPage.getByRole("button", { name: "Book", exact: true })).toBeVisible();
	await expect.element(browserPage.getByRole("button", { name: "Create booking", exact: true })).not.toBeInTheDocument();
	await expect.element(browserPage.getByRole("link", { name: "Admin", exact: true })).not.toBeInTheDocument();
	expect(mocks.slotGetAll).toHaveBeenCalledWith({ facilityId: 7, date: "2026-08-02T00:00:00.000Z" });
	expect(mocks.adminSlotGetAll).not.toHaveBeenCalled();
});

it("customer slot action completes the availability check and goes to the customer booking flow", async () => {
	render(FacilityPage);
	await browserPage.getByRole("button", { name: /Court A at .* 3 of 4 places available/ }).click();
	await browserPage.getByRole("button", { name: "Book", exact: true }).click();
	await expect.poll(() => mocks.goto.mock.calls[0]?.[0]).toBe("/outlet/club/7/slot/slot-1?slotCount=1&date=2026-08-02");
	expect(mocks.available).toHaveBeenCalledWith({ id: "slot-1", slotCount: 1 });
});

it("a failed availability lookup shows a retryable error without navigating", async () => {
	mocks.available.mockRejectedValue(new Error("Availability unavailable"));
	render(FacilityPage);
	await browserPage.getByRole("button", { name: /Court A at .* 3 of 4 places available/ }).click();
	await browserPage.getByRole("button", { name: "Book", exact: true }).click();
	await expect.poll(() => mocks.error.mock.calls.length).toBe(1);
	expect(mocks.goto).not.toHaveBeenCalled();
	expect(mocks.error).toHaveBeenCalledWith("Unable to verify tee time availability. Please try again.");
});

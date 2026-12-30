import { afterEach, expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page } from "vitest/browser";
import type { SlotGetAllResponse } from "#lib/api/index.js";
import PublicSlots from "./public-slots.svelte";

vi.mock("#lib/api/remote/slot.remote.js", () => ({ slotGetContracts: vi.fn() }));

const onBook = vi.fn();
const makeSlot = (id: string, resourceName: string | null, overrides: Partial<SlotGetAllResponse> = {}): SlotGetAllResponse => ({
	id,
	resourceName,
	startDatetime: "2026-08-04T09:00:00Z",
	endDatetime: "2026-08-04T09:10:00Z",
	booked: 1,
	total: 4,
	isEnabled: true,
	isAvailable: true,
	playerNames: [],
	...overrides,
});
const slots = [makeSlot("first", "1st"), makeSlot("tenth", "10th"), makeSlot("later", "1st")];

afterEach(async () => {
	vi.clearAllMocks();
	await page.viewport(1280, 720);
});

it("filters golf tees, announces the result and books from the filtered public slot", async () => {
	await render(PublicSlots, { slots, selectedDate: "2026-08-04", onBook });
	await page.getByRole("button", { name: "10th", exact: true }).click();
	await expect.element(page.getByRole("status")).toHaveTextContent("1 time slot · 10th · 1 available");
	await page.getByRole("button", { name: "Book", exact: true }).click();
	expect(onBook).toHaveBeenCalledWith("tenth", 1, "2026-08-04");
});

it("shows no customer booking actions for unavailable and disabled slots", async () => {
	await render(PublicSlots, {
		slots: [makeSlot("full", "1st", { booked: 4, isAvailable: false }), makeSlot("disabled", "10th", { isEnabled: false })],
		selectedDate: "2026-08-04",
		onBook,
	});
	await expect.element(page.getByText("No Slots Available", { exact: true })).toBeVisible();
	await page.getByRole("button", { name: "1st", exact: true }).click();
	await expect.element(page.getByRole("button", { name: "Book", exact: true })).toBeDisabled();
	await page.getByRole("button", { name: "10th", exact: true }).click();
	await expect.element(page.getByText("Slot unavailable", { exact: true })).toBeVisible();
	await expect.element(page.getByRole("button", { name: "Book", exact: true })).toBeDisabled();
});

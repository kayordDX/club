import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page } from "vitest/browser";
import type { SlotGetAllResponse } from "#lib/api/index.js";
import "../../../layout.css";
import PublicSlots from "./public-slots.svelte";
import { slotGetContracts } from "#lib/api/remote/slot.remote.js";

vi.mock("#lib/api/remote/slot.remote.js", () => ({ slotGetContracts: vi.fn() }));

const slotGetContractsMock = slotGetContracts as unknown as { mockResolvedValue: (_value: unknown) => void };
const rates = [
	{ id: 1, slotId: "tenth", contractId: 1, contractName: "Member", price: 500, canPayLater: false, description: "18 Holes" },
	{ id: 2, slotId: "tenth", contractId: 2, contractName: "Public", price: 750, canPayLater: false, description: "18 Holes" },
];

const onBook = vi.fn();
const makeSlot = (id: string, resourceName: string | null, overrides: Partial<SlotGetAllResponse> = {}): SlotGetAllResponse => ({
	id,
	resourceName,
	startDatetime: "2026-08-04T09:00:00Z",
	endDatetime: "2026-08-04T10:00:00Z",
	booked: 1,
	total: 4,
	isEnabled: true,
	isAvailable: true,
	playerNames: [],
	...overrides,
});
const slots = [
	makeSlot("first", "1st"),
	makeSlot("tenth", "10th"),
	makeSlot("later", "1st", { startDatetime: "2026-08-04T10:00:00Z", endDatetime: "2026-08-04T11:00:00Z" }),
];

beforeEach(async () => {
	vi.clearAllMocks();
	slotGetContractsMock.mockResolvedValue(rates);
	await page.viewport(1280, 720);
});

afterEach(async () => {
	await page.viewport(1280, 720);
});

it("renders a court by time grid and filters tees before booking the selected cell", async () => {
	await render(PublicSlots, { slots, selectedDate: "2026-08-04", onBook });
	await expect.element(page.getByRole("columnheader", { name: "1st", exact: true })).toBeVisible();
	await expect.element(page.getByRole("columnheader", { name: "10th", exact: true })).toBeVisible();
	await expect.element(page.getByRole("rowheader", { name: "09:00", exact: true })).toBeVisible();
	await expect.element(page.getByRole("rowheader", { name: "10:00", exact: true })).toBeVisible();
	await expect.element(page.getByRole("button", { name: "Book", exact: true })).not.toBeInTheDocument();

	await page.getByRole("button", { name: "10th", exact: true }).click();
	await expect.element(page.getByRole("status")).toHaveTextContent("1 tee time · 10th · 1 available");
	await expect.element(page.getByRole("columnheader", { name: "1st", exact: true })).not.toBeInTheDocument();

	const cell = page.getByRole("button", { name: /10th at .* 3 of 4 places available/ });
	await cell.click();
	await expect.element(cell).toHaveAttribute("aria-pressed", "true");
	await expect.element(page.getByText(/Member · 18 Holes/)).toBeVisible();
	await expect.element(page.getByText(/R\s*500,00/)).toBeVisible();
	await expect.element(page.getByText(/Public · 18 Holes/)).toBeVisible();
	await page.getByRole("button", { name: "Book", exact: true }).click();
	expect(onBook).toHaveBeenCalledWith("tenth", 1, "2026-08-04");
});

it("keeps unavailable cells visible and disables customer booking for them", async () => {
	await render(PublicSlots, {
		slots: [makeSlot("full", "1st", { booked: 4, isAvailable: false }), makeSlot("disabled", "10th", { isEnabled: false })],
		selectedDate: "2026-08-04",
		onBook,
	});
	await expect.element(page.getByText("No tee times available", { exact: true })).toBeVisible();
	await expect.element(page.getByRole("button", { name: /1st at .* fully booked/ })).toBeVisible();
	await expect.element(page.getByRole("button", { name: /10th at .* closed/ })).toBeVisible();

	await page.getByRole("button", { name: /1st at .* fully booked/ }).click();
	await expect.element(page.getByRole("button", { name: "Book", exact: true })).toBeDisabled();
	await page.getByRole("button", { name: /10th at .* closed/ }).click();
	await expect.element(page.getByText("Tee time unavailable", { exact: true })).toBeVisible();
	await expect.element(page.getByRole("button", { name: "Book", exact: true })).toBeDisabled();
});

it("switches between the grid and card views", async () => {
	const { container } = await render(PublicSlots, { slots, selectedDate: "2026-08-04", onBook });
	await expect.element(page.getByTestId("availability-grid")).toBeVisible();
	await page.getByRole("button", { name: "Cards", exact: true }).click();
	await expect.element(page.getByTestId("availability-grid")).not.toBeInTheDocument();
	expect(container.querySelectorAll("button").length).toBeGreaterThan(0);
	await expect.element(page.getByRole("button", { name: "Book", exact: true }).first()).toBeVisible();
	await page.getByRole("button", { name: "Grid", exact: true }).click();
	await expect.element(page.getByTestId("availability-grid")).toBeVisible();
});

it("defaults to cards on mobile and shows vertical times in the grid without page overflow", async () => {
	await page.viewport(360, 740);
	const busySlots = Array.from({ length: 6 }, (_, index) =>
		makeSlot(`busy-${index}`, "Court 1", {
			startDatetime: `2026-08-04T${String(9 + index).padStart(2, "0")}:00:00Z`,
			endDatetime: `2026-08-04T${String(10 + index).padStart(2, "0")}:00:00Z`,
		})
	);
	const { container } = await render(PublicSlots, { slots: busySlots, selectedDate: "2026-08-04", onBook });
	await expect.element(page.getByRole("button", { name: "Cards", exact: true })).toHaveAttribute("aria-pressed", "true");
	await expect.element(page.getByTestId("availability-grid")).not.toBeInTheDocument();
	await expect.element(page.getByRole("button", { name: "Book", exact: true }).first()).toBeVisible();
	expect(document.documentElement.scrollWidth).toBeLessThanOrEqual(360);

	await page.getByRole("button", { name: "Grid", exact: true }).click();
	await expect.element(page.getByRole("rowheader", { name: "09:00", exact: true })).toBeVisible();
	await expect.element(page.getByRole("rowheader", { name: "14:00", exact: true })).toBeVisible();
	await expect.element(page.getByRole("columnheader", { name: "Court 1", exact: true })).toBeVisible();
	const grid = container.querySelector<HTMLElement>('[data-testid="availability-grid"]')!;
	expect(grid.scrollWidth).toBeLessThanOrEqual(grid.clientWidth);
	expect(document.documentElement.scrollWidth).toBeLessThanOrEqual(360);
	await page
		.getByRole("button", { name: /Court 1 at .* 3 of 4 places available/ })
		.first()
		.click();
	await expect.element(page.getByRole("button", { name: "Book", exact: true })).toBeEnabled();
});

import { beforeEach, expect, it, vi } from "vitest";
import { page } from "vitest/browser";
import { render } from "vitest-browser-svelte";
import Harness from "#lib/components/testing/booking-player-search-harness.svelte";
import { slotSearchPlayer } from "#lib/api/remote/slot.remote.js";

const searchPlayerMock = slotSearchPlayer as unknown as {
	mockReset(): void;
	mockImplementation(fn: (args: { slotId: string; params: { query: string } }) => Promise<unknown>): void;
	mockResolvedValue(value: unknown): void;
};

const searches = {
	"taylor@example.test": {
		userId: "player-2",
		firstName: "Taylor",
		lastName: "Member",
		email: "taylor@example.test",
		phoneNumber: "0825550102",
		contracts: [
			{ id: 42, slotId: "slot-1", contractId: 2, contractName: "Member", price: 80, validationId: null, canPayLater: false, description: "Member 18" },
		],
	},
	"jordan@example.test": {
		userId: "player-3",
		firstName: "Jordan",
		lastName: "Member",
		email: "jordan@example.test",
		phoneNumber: "0825550103",
		contracts: [
			{ id: 43, slotId: "slot-1", contractId: 2, contractName: "Member", price: 90, validationId: null, canPayLater: false, description: "Member 18" },
		],
	},
	"riley@example.test": {
		userId: "player-4",
		firstName: "Riley",
		lastName: "Member",
		email: "riley@example.test",
		phoneNumber: "0825550104",
		contracts: [
			{ id: 44, slotId: "slot-1", contractId: 2, contractName: "Member", price: 70, validationId: null, canPayLater: false, description: "Member 18" },
		],
	},
} as const;

vi.mock("#lib/auth", () => ({
	useUser: () => ({
		sub: "self-user-id",
		name: "Casey Customer",
		email: "casey@example.test",
		phone_number: "0821234567",
	}),
}));
vi.mock("#lib/api/remote/slot.remote.js", () => ({
	slotGetAll: vi.fn(),
	slotGetContracts: vi.fn(),
	slotSearchPlayer: vi.fn(),
}));
vi.mock("#lib/api/remote/extra.remote.js", () => ({ extraGetFacility: vi.fn() }));

beforeEach(() => {
	searchPlayerMock.mockReset();
	searchPlayerMock.mockImplementation(async ({ params }) => {
		return (searches[params.query as keyof typeof searches] ?? null) as never;
	});
});

it("books for myself and searches four different players with their own contracts", async () => {
	const save = vi.fn().mockResolvedValue(undefined);
	render(Harness, { onSubmit: save });

	await expect.element(page.getByRole("button", { name: "Book for myself", exact: true })).toHaveLength(4);
	await expect.element(page.getByRole("button", { name: "Book for someone else", exact: true })).toHaveLength(4);
	await expect.element(page.getByLabelText("Name")).not.toBeInTheDocument();

	await page.getByRole("button", { name: "Book for myself", exact: true }).first().click();
	await expect.element(page.getByLabelText("Name")).toHaveValue("Casey Customer");
	await expect.element(page.getByRole("button", { name: "Book for someone else", exact: true })).toHaveLength(3);
	await expect.element(page.getByRole("button", { name: "Book for myself", exact: true }).first()).toBeDisabled();

	for (const [query, result] of Object.entries(searches)) {
		await page.getByRole("button", { name: "Book for someone else", exact: true }).first().click();
		await page.getByLabelText("Search player").fill(query);
		await page.getByRole("button", { name: "Search", exact: true }).click();
		await page.getByRole("button", { name: `Add ${result.firstName} ${result.lastName}`, exact: true }).click();
	}

	await expect.element(page.getByLabelText("Booking review").getByText("Casey Customer, Taylor Member, Jordan Member, Riley Member")).toBeVisible();
	await expect.element(page.getByLabelText("Booking review").getByText("R 340,00")).toBeVisible();
	await page.getByRole("button", { name: "Save changes" }).click();

	expect(save).toHaveBeenCalledExactlyOnceWith({
		players: [
			{ name: "Casey Customer", cellNo: "0821234567", email: "casey@example.test", contractId: "40", userId: "self-user-id" },
			{ name: "Taylor Member", cellNo: "0825550102", email: "taylor@example.test", contractId: "42", userId: "player-2" },
			{ name: "Jordan Member", cellNo: "0825550103", email: "jordan@example.test", contractId: "43", userId: "player-3" },
			{ name: "Riley Member", cellNo: "0825550104", email: "riley@example.test", contractId: "44", userId: "player-4" },
		],
		extras: [],
	});
});

it("shows manual entry when no registered player is found", async () => {
	searchPlayerMock.mockResolvedValue(null as never);
	render(Harness, { onSubmit: vi.fn() });

	await page.getByRole("button", { name: "Book for someone else", exact: true }).first().click();
	await page.getByLabelText("Search player").fill("unknown@example.test");
	await page.getByRole("button", { name: "Search", exact: true }).click();
	await expect.element(page.getByText(/No registered player found/)).toBeVisible();
	await page.getByRole("button", { name: "Enter details manually" }).click();
	await expect.element(page.getByLabelText("Name")).toBeVisible();
});

it("prevents adding the same registered player to two slots", async () => {
	searchPlayerMock.mockResolvedValue(searches["taylor@example.test"] as never);
	render(Harness, { onSubmit: vi.fn() });

	await page.getByRole("button", { name: "Book for someone else", exact: true }).first().click();
	await page.getByLabelText("Search player").fill("taylor@example.test");
	await page.getByRole("button", { name: "Search", exact: true }).click();
	await page.getByRole("button", { name: "Add Taylor Member", exact: true }).click();
	await page.getByRole("button", { name: "Book for someone else", exact: true }).first().click();
	await page.getByLabelText("Search player").fill("taylor@example.test");
	await page.getByRole("button", { name: "Search", exact: true }).click();
	await expect.element(page.getByRole("button", { name: "Add Taylor Member (already added)", exact: true })).toBeDisabled();
});

it("invalidates searched contract options when the booking moves to another slot", async () => {
	render(Harness, { onSubmit: vi.fn(), movable: true, playerCount: 1 });
	await page.getByRole("button", { name: "Book for someone else", exact: true }).first().click();
	await page.getByLabelText("Search player").fill("taylor@example.test");
	await page.getByRole("button", { name: "Search", exact: true }).click();
	await page.getByRole("button", { name: "Add Taylor Member", exact: true }).click();
	await expect.element(page.getByLabelText("Booking review").getByText("R 80,00").last()).toBeVisible();

	await page.getByRole("button", { name: "Move slot", exact: true }).click();
	await expect.element(page.getByText("Correct selections before saving")).toBeVisible();
	await expect.element(page.getByRole("button", { name: "Save changes", exact: true })).toBeDisabled();
	await page.getByRole("combobox", { name: "Contract", exact: true }).click();
	await expect.element(page.getByRole("option", { name: "Member Member 18 - R 80.00", exact: true }).first()).not.toBeInTheDocument();
	await page.getByRole("option", { name: "Destination Destination 18 - R 120.00", exact: true }).click();
	await expect.element(page.getByText("Correct selections before saving")).not.toBeInTheDocument();
	await expect.element(page.getByLabelText("Booking review").getByText("R 120,00").last()).toBeVisible();
});

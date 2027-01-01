import { beforeEach, expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page } from "vitest/browser";
import AdminSidebarHarness from "./AdminSidebarHarness.svelte";

const mocks = vi.hoisted(() => ({
	facilities: [
		{ id: 7, name: "Facility Seven" },
		{ id: 8, name: "Facility Eight" },
	],
}));

vi.mock("$app/env", () => ({ browser: true }));
vi.mock("$app/navigation", () => ({ goto: vi.fn() }));
vi.mock("$app/paths", () => ({ resolve: (path: string) => `/${path.replace("/(protected)/", "")}` }));
vi.mock("$app/state", () => ({
	page: { params: { slug: "club", id: "7" }, url: new URL("http://localhost/outlet/club/7/admin/bookings") },
}));
vi.mock("@tanstack/svelte-query", () => ({
	createQuery: () => ({
		data: {
			slug: "club",
			name: "Riverside Club",
			facilities: mocks.facilities,
		},
	}),
}));
vi.mock("#lib/api/remote/outlet.remote.js", () => ({ outletGetBasic: vi.fn() }));

beforeEach(async () => {
	mocks.facilities = [
		{ id: 7, name: "Facility Seven" },
		{ id: 8, name: "Facility Eight" },
	];
	await page.viewport(1280, 720);
});

it("hides coming-soon admin links and keeps implemented facility tools reachable", async () => {
	render(AdminSidebarHarness);

	await expect.element(page.getByRole("link", { name: "Daily schedule" })).toBeVisible();
	await expect.element(page.getByRole("link", { name: "Bookings" })).toBeVisible();
	await expect.element(page.getByRole("combobox", { name: "Switch facility" })).toBeVisible();
	await expect.element(page.getByRole("link", { name: "Payments", exact: true })).not.toBeInTheDocument();
	await expect.element(page.getByRole("link", { name: "Outlet", exact: true })).not.toBeInTheDocument();
	await expect.element(page.getByRole("link", { name: "Rules", exact: true })).not.toBeInTheDocument();

	await expect.element(page.getByText("Riverside Club", { exact: true })).toBeVisible();
	await page.getByRole("button", { name: "Facility", exact: true }).click();
	await expect.element(page.getByRole("link", { name: "Contracts" })).toBeVisible();
	await expect.element(page.getByRole("link", { name: "Vouchers" })).toBeVisible();
	await expect.element(page.getByRole("link", { name: "Bulk Upload" })).toBeVisible();
});

it("shows the outlet and current facility when only one facility is available", async () => {
	mocks.facilities = [{ id: 7, name: "Facility Seven" }];
	render(AdminSidebarHarness);

	await expect.element(page.getByText("Riverside Club", { exact: true })).toBeVisible();
	await expect.element(page.getByTestId("current-facility")).toHaveTextContent("Facility Seven");
	await expect.element(page.getByRole("combobox", { name: "Switch facility" })).not.toBeInTheDocument();
});

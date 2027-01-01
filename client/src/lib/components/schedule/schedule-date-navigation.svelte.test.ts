import { expect, it, vi } from "vitest";
import { render } from "vitest-browser-svelte";
import { page } from "vitest/browser";
import { facilityToday } from "#lib/booking/date.js";
import ScheduleDateNavigation from "./schedule-date-navigation.svelte";

it("jumps back to today from another date", async () => {
	const today = facilityToday();
	const onChange = vi.fn();
	render(ScheduleDateNavigation, { value: today.add({ days: 3 }), onChange });

	await page.getByRole("button", { name: "Today", exact: true }).click();
	expect(onChange).toHaveBeenCalledExactlyOnceWith(today.toString());
});

it("disables the Today shortcut when today is already selected", async () => {
	render(ScheduleDateNavigation, { value: facilityToday(), onChange: vi.fn() });

	await expect.element(page.getByRole("button", { name: "Today", exact: true })).toBeDisabled();
});

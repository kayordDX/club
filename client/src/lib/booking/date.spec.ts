import { describe, expect, it } from "vitest";

import {
	facilityDateFromIso,
	facilityDateStringToApi,
	facilityDateToApi,
	formatFacilityDate,
	formatFacilityDateString,
	nextFacilityDateString,
	parseFacilityDate,
	resolveFacilityDate,
} from "./date";

describe("facility calendar dates", () => {
	it("serializes a selected date as UTC midnight without a local-timezone shift", () => {
		const selected = parseFacilityDate("2026-08-02");

		expect(selected?.toString()).toBe("2026-08-02");
		expect(facilityDateToApi(selected!)).toBe("2026-08-02T00:00:00.000Z");
		expect(facilityDateStringToApi("2026-08-02")).toBe("2026-08-02T00:00:00.000Z");
	});

	it("keeps boundary dates on the same calendar day at midnight and month ends", () => {
		expect(facilityDateStringToApi("2026-08-02")).toBe("2026-08-02T00:00:00.000Z");
		expect(nextFacilityDateString("2026-08-31")).toBe("2026-09-01");
		expect(facilityDateFromIso("2026-08-02T00:00:00.000Z")).toBe("2026-08-02");
		expect(formatFacilityDate(parseFacilityDate("2026-08-02")!)).toContain("2");
	});

	it("falls back to the current facility date for missing or invalid values", () => {
		const fallback = resolveFacilityDate("not-a-date");
		expect(fallback.toString()).toMatch(/^\d{4}-\d{2}-\d{2}$/);
		expect(parseFacilityDate("")).toBeUndefined();
		expect(facilityDateStringToApi("bad")).toBeUndefined();
	});

	it("formats date-only facility values in UTC even in a UTC-negative local timezone", () => {
		const original = process.env.TZ;
		const expected = formatFacilityDateString("2026-08-02");
		expect(expected).toContain("2");
		expect(expected).not.toContain("1 August");
		try {
			process.env.TZ = "America/Los_Angeles";
			expect(formatFacilityDateString("2026-08-02")).toBe(expected);
			expect(formatFacilityDate(parseFacilityDate("2026-08-02")!)).toBe(expected);
		} finally {
			process.env.TZ = original;
		}
	});
});

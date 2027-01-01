import { DateFormatter, type CalendarDate, parseDate, today } from "@internationalized/date";

/**
 * Slots are stored and queried against UTC calendar dates (see SlotGetAll and
 * AdminSlotGetAll). Date navigation, URL values and API queries all use this
 * single calendar-date rule so selecting a date never shifts across midnight.
 */
export const FACILITY_TIME_ZONE = "UTC";

const FACILITY_DATE_FORMATTER = new DateFormatter("en-ZA", {
	dateStyle: "long",
	timeZone: FACILITY_TIME_ZONE,
});

export const facilityToday = (): CalendarDate => today(FACILITY_TIME_ZONE);

export const parseFacilityDate = (value?: string | null): CalendarDate | undefined => {
	if (!value) return undefined;
	try {
		return parseDate(value.slice(0, 10));
	} catch {
		return undefined;
	}
};

export const resolveFacilityDate = (value?: string | null): CalendarDate => parseFacilityDate(value) ?? facilityToday();

export const facilityDateToApi = (date: CalendarDate): string => `${date.toString()}T00:00:00.000Z`;

export const facilityDateStringToApi = (value?: string | null): string | undefined => {
	const date = parseFacilityDate(value);
	return date ? facilityDateToApi(date) : undefined;
};

export const nextFacilityDateString = (value?: string | null): string | undefined => parseFacilityDate(value)?.add({ days: 1 }).toString();

export const formatFacilityDate = (date: CalendarDate): string => FACILITY_DATE_FORMATTER.format(date.toDate(FACILITY_TIME_ZONE));

export const formatFacilityDateString = (value?: string | null): string => {
	const date = parseFacilityDate(value);
	return date ? formatFacilityDate(date) : "—";
};

export const facilityDateFromIso = (value?: string | null): string => value?.slice(0, 10) ?? "";

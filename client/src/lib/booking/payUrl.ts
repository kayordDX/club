import type { ResolvedPathname } from "$app/types";
import { facilityToday } from "#lib/booking/date.js";

type BookingPathFields = {
	outletSlug?: string | null;
	facilityId?: number | null;
	slotId?: string | null;
	slotStartDatetime?: string | null;
};

/**
 * Builds the pay page URL for a booking using the outlet/facility path resolved
 * from the database. Used after editing a booking so the payment flow is the
 * same no matter where the edit page was opened from.
 */
export const getBookingPayUrl = (bookingId: number, path: BookingPathFields, slotCount: number): ResolvedPathname => {
	if (!path.outletSlug || !path.facilityId) return `/bookings/${bookingId}` as ResolvedPathname;

	const params = new URLSearchParams();

	if (path.slotStartDatetime) {
		params.set("date", path.slotStartDatetime.slice(0, 10));
	}

	if (path.slotId) {
		params.set("slotId", path.slotId);
	}

	if (slotCount > 0) {
		params.set("slotCount", String(slotCount));
	}

	const query = params.toString();

	return `/outlet/${path.outletSlug}/${path.facilityId}/booking/${bookingId}/pay${query ? `?${query}` : ""}` as ResolvedPathname;
};

/** Builds a rebook path for an expired booking, returning to the facility schedule. */
export const getBookingRebookUrl = (path: BookingPathFields): ResolvedPathname => {
	if (!path.outletSlug || !path.facilityId) return "/bookings" as ResolvedPathname;

	const slotDate = path.slotStartDatetime?.slice(0, 10);
	const date = slotDate && slotDate >= facilityToday().toString() ? slotDate : undefined;
	const pathname = `/outlet/${path.outletSlug}/${path.facilityId}`;
	return (date ? `${pathname}?date=${encodeURIComponent(date)}` : pathname) as ResolvedPathname;
};

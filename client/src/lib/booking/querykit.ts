import type { SortingState } from "@tanstack/svelte-table";
import { facilityDateStringToApi, nextFacilityDateString } from "./date";

const quoteFilterValue = (value: string) => value.trim().replaceAll('"', " ");

/**
 * Convert TanStack table sorting state into a QueryKit sort string.
 * Produces the same format the data-table URL encoder uses, e.g. "-slotStartDatetime,id",
 * which QueryKit accepts as-is (desc via the leading `-`).
 */
export const sortingToQueryKitSorts = (sorting: SortingState): string | undefined => {
	if (sorting.length === 0) return undefined;
	return sorting.map((s) => `${s.desc ? "-" : ""}${s.id}`).join(",");
};

/**
 * Build a QueryKit filter expression for the booking list tables.
 *
 * - `status` filters by the booking status id. Because the backend exposes Expired as a
 *   derived status, selecting Expired returns pending bookings past their expiry.
 * - `search` matches an exact booking id, but only when the text is a whole number so a
 *   half-typed/partial value doesn't silently drop every row.
 *
 * QueryKit resolves property names case-insensitively, so the camelCase names map to the
 * PascalCase DTO properties on the server.
 */
export const buildBookingFilters = ({ status, search }: { status?: number | null; search?: string | null }): string | undefined => {
	const parts: string[] = [];
	if (status != null) parts.push(`bookingStatusId == ${status}`);
	const trimmed = (search ?? "").trim();
	if (/^\d+$/.test(trimmed)) parts.push(`id == ${trimmed}`);
	return parts.length > 0 ? parts.join(" && ") : undefined;
};

export type AdminPaymentState = "all" | "paid" | "partial" | "unpaid";

export type AdminBookingFilterInput = {
	status?: number | null;
	bookingSearch?: string | null;
	customerSearch?: string | null;
	paymentState?: AdminPaymentState | null;
	resource?: string | null;
	dateFrom?: string | null;
	dateTo?: string | null;
};

/** Build a QueryKit filter expression for the admin bookings table. */
export const buildAdminBookingFilters = ({
	status,
	bookingSearch,
	customerSearch,
	paymentState,
	resource,
	dateFrom,
	dateTo,
}: AdminBookingFilterInput): string | undefined => {
	const parts: string[] = [];
	if (status != null) parts.push(`bookingStatusId == ${status}`);

	const bookingTerm = (bookingSearch ?? "").trim();
	if (/^\d+$/.test(bookingTerm)) parts.push(`id == ${bookingTerm}`);

	const customerTerm = quoteFilterValue(customerSearch ?? "");
	if (customerTerm) parts.push(`(customerName, customerEmail, customerPhone) @=* "${customerTerm}"`);

	switch (paymentState) {
		case "paid":
			parts.push("isPaid == true");
			break;
		case "partial":
			parts.push("isPaid == false && amountPaid > 0");
			break;
		case "unpaid":
			parts.push("isPaid == false && amountPaid == 0");
			break;
	}

	const resourceTerm = quoteFilterValue(resource ?? "");
	if (resourceTerm) parts.push(`resourceName @=* "${resourceTerm}"`);

	const fromApi = facilityDateStringToApi(dateFrom);
	if (fromApi) parts.push(`slotStartDatetime >= "${fromApi}"`);
	const nextDay = nextFacilityDateString(dateTo);
	if (nextDay) parts.push(`slotStartDatetime < "${facilityDateStringToApi(nextDay)}"`);

	return parts.length > 0 ? parts.join(" && ") : undefined;
};

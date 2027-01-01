import { describe, expect, it } from "vitest";

import { getRemoteErrorMessage } from "./errors";

describe("getRemoteErrorMessage", () => {
	it("reads the message from SvelteKit HandledHttpError bodies", () => {
		expect(getRemoteErrorMessage({ status: 400, body: { status: 400, message: "No places remaining for this tee time" } }, "Fallback")).toBe(
			"No places remaining for this tee time"
		);
	});

	it("joins validation errors from a remote error body", () => {
		expect(getRemoteErrorMessage({ status: 400, body: { errors: { Name: ["Name is required"], Email: ["Email is invalid"] } } }, "Fallback")).toBe(
			"Name is required Email is invalid"
		);
	});

	it("handles plain errors and falls back for unknown values", () => {
		expect(getRemoteErrorMessage(new Error("Plain error"), "Fallback")).toBe("Plain error");
		expect(getRemoteErrorMessage({ cause: "Caused error" }, "Fallback")).toBe("Caused error");
		expect(getRemoteErrorMessage(null, "Fallback")).toBe("Fallback");
	});
});

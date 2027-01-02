import { describe, expect, it, vi } from "vitest";
import { randomBytes } from "node:crypto";
import type { Cookies } from "@sveltejs/kit";
import { consumePendingLogin, readSession, setPendingLogin, writeSession, clearSession } from "./session";
import type { SessionPayload } from "./session";

/** Minimal in-memory Cookies double. */
function fakeCookies(capturedOptions?: Map<string, Parameters<Cookies["set"]>[2]>): Cookies {
	const store = new Map<string, string>();
	const cookie: Cookies = {
		get(name) {
			return store.get(name);
		},
		getAll() {
			return [...store.entries()].map(([name, value]) => ({ name, value }));
		},
		set(name, value, options) {
			store.set(name, value);
			capturedOptions?.set(name, options);
		},
		delete(name) {
			store.delete(name);
		},
		parse: vi.fn(),
		serialize() {
			return "";
		},
	};
	return cookie;
}

function payload(accessToken = "tok"): SessionPayload {
	return {
		user: {
			sub: "sub-1",
			username: "alice",
			name: "Alice",
			email: "a@b.c",
			firstName: "Alice",
			lastName: "Smith",
		},
		tokens: { accessToken, refreshToken: "rt", idToken: "id", expiresAt: Date.now() + 60_000 },
	};
}

describe("session cookie", () => {
	it("round-trips a session through write/read", () => {
		const cookies = fakeCookies();
		writeSession(cookies, payload("abc"), false);
		expect(readSession(cookies)?.tokens.accessToken).toBe("abc");
		expect(readSession(cookies)?.user.username).toBe("alice");
	});

	it("sets a 30-day session cookie maxAge matching the offline session idle timeout", () => {
		const options = new Map<string, Parameters<Cookies["set"]>[2]>();
		const cookies = fakeCookies(options);
		writeSession(cookies, payload(), false);
		expect(options.get("sid")?.maxAge).toBe(60 * 60 * 24 * 30);
	});

	it("survives chunking for large token payloads", () => {
		const cookies = fakeCookies();
		// Simulate a fat Keycloak access token (~5KB). Random hex is used so the
		// session payload can't be compressed away into a single cookie.
		const big = randomBytes(2500).toString("hex");
		writeSession(cookies, payload(big), false);

		// More than the bare `sid` cookie should exist (chunked).
		const names = [...(cookies.getAll() as { name: string }[])].map((c) => c.name);
		expect(names.filter((n) => n === "sid" || n.startsWith("sid.")).length).toBeGreaterThan(1);

		expect(readSession(cookies)?.tokens.accessToken).toBe(big);
	});

	it("shrinks chunk count when rewritten smaller", () => {
		const cookies = fakeCookies();
		writeSession(cookies, payload("x".repeat(5_000)), false);
		writeSession(cookies, payload("tiny"), false);

		const names = (cookies.getAll() as { name: string }[]).map((c) => c.name).filter((n) => n === "sid" || n.startsWith("sid."));
		// Leftover higher-index chunks from the larger value must be gone.
		expect(names).toEqual(["sid"]);
		expect(readSession(cookies)?.tokens.accessToken).toBe("tiny");
	});

	it("fails closed when a chunk is tampered with", () => {
		const cookies = fakeCookies();
		writeSession(cookies, payload(), false);
		// Change a significant encoded byte; trailing base64 padding bits can decode identically.
		const encrypted = cookies.get("sid")!;
		cookies.set("sid", (encrypted[0] === "A" ? "B" : "A") + encrypted.slice(1), { path: "/" });
		expect(readSession(cookies)).toBeUndefined();
	});

	it("clearSession removes every chunk", () => {
		const cookies = fakeCookies();
		writeSession(cookies, payload("x".repeat(5_000)), false);
		clearSession(cookies);
		expect(readSession(cookies)).toBeUndefined();
	});

	it("pending login is consumed exactly once", () => {
		const cookies = fakeCookies();
		setPendingLogin(cookies, { state: "s", nonce: "n", verifier: "v", next: "/x" }, false);
		expect(consumePendingLogin(cookies)).toEqual({ state: "s", nonce: "n", verifier: "v", next: "/x" });
		// Cookie is cleared after consumption.
		expect(consumePendingLogin(cookies)).toBeUndefined();
	});
});

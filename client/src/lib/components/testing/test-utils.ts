import { vi } from "vitest";

export interface Deferred<T> {
	promise: Promise<T>;
	resolve: (value: T | PromiseLike<T>) => void;
	reject: (reason?: unknown) => void;
}

/** Creates a promise settled explicitly by the test (useful for pending/loading states). */
export function createDeferred<T = void>(): Deferred<T> {
	let resolve!: Deferred<T>["resolve"];
	let reject!: Deferred<T>["reject"];
	const promise = new Promise<T>((res, rej) => {
		resolve = res;
		reject = rej;
	});
	return { promise, resolve, reject };
}

export type RemoteQuery<T> = Promise<T> & { refresh: () => Promise<void> };

/**
 * Mimics a SvelteKit remote query result: an awaitable value with `refresh()`.
 * Pass a refresh callback to simulate refresh failures; components usually `await refresh()` before awaiting the value.
 */
export function remoteQuery<T>(value: T | PromiseLike<T>, refresh: () => Promise<void> | void = () => undefined): RemoteQuery<T> {
	const refreshMock = vi.fn(async () => {
		await refresh();
	});
	return Object.assign(Promise.resolve(value), { refresh: refreshMock });
}

/** A remote query that stays pending so tests can assert loading states. */
export function pendingRemoteQuery<T = never>(): RemoteQuery<T> {
	return remoteQuery<T>(new Promise<T>(() => {}));
}

type ErrorLike = {
	message?: unknown;
	body?: unknown;
	cause?: unknown;
};

const collectErrorMessages = (value: unknown): string[] => {
	if (!value || typeof value !== "object") return [];
	const messages: string[] = [];
	for (const entry of Object.values(value)) {
		if (Array.isArray(entry)) {
			messages.push(...entry.filter((item): item is string => typeof item === "string" && item.trim().length > 0));
		} else if (typeof entry === "string" && entry.trim().length > 0) {
			messages.push(entry);
		}
	}
	return messages;
};

/** Extracts a user-facing message from SvelteKit remote errors (HandledHttpError) or plain Error values. */
export function getRemoteErrorMessage(cause: unknown, fallback: string): string {
	if (cause && typeof cause === "object") {
		const error = cause as ErrorLike;

		if (error.body && typeof error.body === "object") {
			const body = error.body as { message?: unknown; errors?: unknown };
			if (typeof body.message === "string" && body.message.trim()) return body.message;
			const messages = collectErrorMessages(body.errors);
			if (messages.length) return messages.join(" ");
		}

		if (typeof error.cause === "string" && error.cause.trim()) return error.cause;
		if (cause instanceof Error && cause.message.trim()) return cause.message;
		if (typeof error.message === "string" && error.message.trim()) return error.message;
	}

	return fallback;
}

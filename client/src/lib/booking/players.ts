/**
 * Shared helpers for the player forms used by the slot (booking creation) and
 * booking edit pages.
 */

export type PlayerDraft = {
	userId?: string;
	name: string;
	cellNo: string;
	email: string;
	contractId: string;
};

type ProfileLike = {
	name?: string | null;
	email?: string | null;
	phone_number?: string | null;
};

type PlayerSearchResultLike = {
	userId: string;
	firstName?: string | null;
	lastName?: string | null;
	email?: string | null;
	phoneNumber?: string | null;
	contracts: Array<{ id: number }>;
};

/** Creates `count` empty player drafts. */
export const createPlayers = (count: number): PlayerDraft[] =>
	Array.from({ length: count }, () => ({
		name: "",
		cellNo: "",
		email: "",
		contractId: "",
	}));

/** True when the player has no contact identity yet. */
export const isEmptyPlayer = (player?: PlayerDraft | null): boolean => !player || (!player.name.trim() && !player.cellNo.trim() && !player.email.trim());

/**
 * Fills a player with the signed-in user's profile (the "Me" button).
 * Mirrors the existing slot page behaviour: fields the profile doesn't have
 * are cleared to an empty string.
 */
export const applyProfileToPlayer = (player: PlayerDraft, profile?: ProfileLike | null): PlayerDraft => ({
	...player,
	name: profile?.name ?? "",
	email: profile?.email ?? "",
	cellNo: profile?.phone_number ?? "",
});

/** Fills a player from the signed-in/selected profile and links their account id. */
export const applySelfToPlayer = (player: PlayerDraft, profile?: ProfileLike | null, userId?: string): PlayerDraft => {
	const next = applyProfileToPlayer(player, profile);
	if (userId) next.userId = userId;
	else delete next.userId;
	return next;
};

/**
 * Fills a player from a registered-player search result, selecting the first
 * contract the player is eligible for unless their existing contract is valid.
 */
export const applySearchResultToPlayer = (player: PlayerDraft, result: PlayerSearchResultLike): PlayerDraft => {
	const name = [result.firstName, result.lastName].filter(Boolean).join(" ") || result.email || result.phoneNumber || "";
	const eligibleContractIds = new Set(result.contracts.map((contract) => String(contract.id)));
	const contractId =
		player.contractId && eligibleContractIds.has(player.contractId) ? player.contractId : result.contracts[0] ? String(result.contracts[0].id) : "";
	return {
		...player,
		userId: result.userId,
		name,
		cellNo: result.phoneNumber ?? "",
		email: result.email ?? "",
		contractId,
	};
};

/**
 * Propagates the first player's contract to every other player whose contract
 * has not been set yet. Players that already have a contract are left untouched,
 * so the first player's selection never overrides an existing contract.
 */
export const applyFirstPlayerContract = (players: PlayerDraft[]): PlayerDraft[] => {
	const firstContractId = players[0]?.contractId;
	if (!firstContractId || players.length < 2) return players;

	return players.map((player, index) => {
		if (index === 0 || player.contractId) return player;
		return { ...player, contractId: firstContractId };
	});
};

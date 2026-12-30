import { describe, expect, it } from "vitest";

import { applyFirstPlayerContract, applyProfileToPlayer, applySearchResultToPlayer, applySelfToPlayer, createPlayers, isEmptyPlayer } from "./players";

describe("createPlayers", () => {
	it("creates the requested number of empty players", () => {
		expect(createPlayers(3)).toEqual([
			{ name: "", cellNo: "", email: "", contractId: "" },
			{ name: "", cellNo: "", email: "", contractId: "" },
			{ name: "", cellNo: "", email: "", contractId: "" },
		]);
	});
});

describe("applyFirstPlayerContract", () => {
	it("propagates the first player's contract to players without a contract", () => {
		const players = [
			{ name: "A", cellNo: "1", email: "a@x.com", contractId: "10" },
			{ name: "B", cellNo: "2", email: "b@x.com", contractId: "" },
			{ name: "C", cellNo: "3", email: "c@x.com", contractId: "" },
		];

		expect(applyFirstPlayerContract(players)).toEqual([
			{ name: "A", cellNo: "1", email: "a@x.com", contractId: "10" },
			{ name: "B", cellNo: "2", email: "b@x.com", contractId: "10" },
			{ name: "C", cellNo: "3", email: "c@x.com", contractId: "10" },
		]);
	});

	it("does not override contracts that are already set", () => {
		const players = [
			{ name: "A", cellNo: "1", email: "a@x.com", contractId: "10" },
			{ name: "B", cellNo: "2", email: "b@x.com", contractId: "20" },
			{ name: "C", cellNo: "3", email: "c@x.com", contractId: "" },
		];

		expect(applyFirstPlayerContract(players)).toEqual([
			{ name: "A", cellNo: "1", email: "a@x.com", contractId: "10" },
			{ name: "B", cellNo: "2", email: "b@x.com", contractId: "20" },
			{ name: "C", cellNo: "3", email: "c@x.com", contractId: "10" },
		]);
	});

	it("does nothing when the first player has no contract", () => {
		const players = [
			{ name: "A", cellNo: "1", email: "a@x.com", contractId: "" },
			{ name: "B", cellNo: "2", email: "b@x.com", contractId: "" },
		];

		expect(applyFirstPlayerContract(players)).toEqual(players);
	});

	it("does nothing for a single player", () => {
		const players = [{ name: "A", cellNo: "1", email: "a@x.com", contractId: "10" }];

		expect(applyFirstPlayerContract(players)).toEqual(players);
	});
});

describe("applyProfileToPlayer", () => {
	it("fills player details from the profile while keeping the contract", () => {
		const player = { name: "", cellNo: "", email: "", contractId: "10" };

		expect(applyProfileToPlayer(player, { name: "Jaco", email: "jaco@example.com", phone_number: "0842502311" })).toEqual({
			name: "Jaco",
			cellNo: "0842502311",
			email: "jaco@example.com",
			contractId: "10",
		});
	});

	it("clears fields missing from the profile", () => {
		const player = { name: "Old", cellNo: "082", email: "old@example.com", contractId: "10" };

		expect(applyProfileToPlayer(player, {})).toEqual({ name: "", cellNo: "", email: "", contractId: "10" });
	});
});

describe("isEmptyPlayer", () => {
	it("treats a player with only a propagated contract as empty", () => {
		expect(isEmptyPlayer({ name: "", cellNo: "", email: "", contractId: "10" })).toBe(true);
	});

	it("is false once contact details exist", () => {
		expect(isEmptyPlayer({ name: "Taylor", cellNo: "", email: "", contractId: "" })).toBe(false);
	});
});

describe("applySelfToPlayer", () => {
	it("fills the profile and links the current account", () => {
		const player = { name: "", cellNo: "", email: "", contractId: "10" };
		expect(applySelfToPlayer(player, { name: "Casey", email: "casey@example.com", phone_number: "0821234567" }, "self-id")).toEqual({
			name: "Casey",
			cellNo: "0821234567",
			email: "casey@example.com",
			contractId: "10",
			userId: "self-id",
		});
	});
});

describe("applySearchResultToPlayer", () => {
	it("fills a searched player and selects their eligible contract", () => {
		const player = { name: "", cellNo: "", email: "", contractId: "10" };
		expect(
			applySearchResultToPlayer(player, {
				userId: "player-2",
				firstName: "Taylor",
				lastName: "Member",
				email: "taylor@example.test",
				phoneNumber: "0825550102",
				contracts: [{ id: 42 }],
			})
		).toEqual({
			userId: "player-2",
			name: "Taylor Member",
			cellNo: "0825550102",
			email: "taylor@example.test",
			contractId: "42",
		});
	});

	it("keeps the existing contract when the searched player is eligible for it", () => {
		const player = { name: "", cellNo: "", email: "", contractId: "42" };
		const result = applySearchResultToPlayer(player, {
			userId: "player-2",
			firstName: "Taylor",
			lastName: "Member",
			contracts: [{ id: 42 }, { id: 43 }],
		});
		expect(result.contractId).toBe("42");
	});
});

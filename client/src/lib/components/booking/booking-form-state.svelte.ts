import { untrack } from "svelte";
import type { SlotSearchPlayerResponse } from "#lib/api/index.js";
import { createAppForm } from "#lib/components/Form/index.js";
import { applyFirstPlayerContract, applySearchResultToPlayer, applySelfToPlayer, isEmptyPlayer, type PlayerDraft } from "#lib/booking/players.js";
import { getSelectedExtrasTotal } from "#lib/booking/pricing.js";
import { getPlayersSchema, type BookingExtraOption, type BookingFormSubmitHandler, type SelectedExtra } from "#lib/booking/schema.js";

export type ContractOption = { id: number; contractName: string; description?: string | null; price: number };
export type Profile = { name?: string | null; email?: string | null; phone_number?: string | null; sub?: string };

export type BookingFormStateOptions = {
	slotId: () => string;
	initialPlayers: () => PlayerDraft[];
	initialExtras: () => SelectedExtra[];
	contracts: () => ContractOption[];
	preservedContracts?: () => ContractOption[];
	availableExtras?: () => BookingExtraOption[] | undefined;
	optionalContactDetails?: () => boolean;
	optionsLoading?: () => boolean;
	enforceCapacity?: () => boolean;
	remainingSlots?: () => number | undefined;
	profileShortcutUser?: () => Profile | null | undefined;
	profileShortcutUserId?: () => string | undefined;
	user?: Profile;
	onSubmit: BookingFormSubmitHandler;
};

export function createBookingFormState(options: BookingFormStateOptions) {
	const initialPlayers = untrack(() => options.initialPlayers());
	const initialExtras = untrack(() => options.initialExtras());
	const initialOptionalContactDetails = untrack(() => options.optionalContactDetails?.() ?? false);

	let selectedExtras = $state<Array<SelectedExtra>>(initialExtras);
	let searchedContracts = $state<Record<string, Array<ContractOption>>>({});
	let searchPlayerIndex = $state<number | null>(null);
	let manualPlayerIndex = $state<number | null>(null);

	const contracts = $derived(options.contracts());
	const preservedContracts = $derived(options.preservedContracts?.() ?? []);
	const availableExtras = $derived(options.availableExtras?.());
	const optionsLoading = $derived(options.optionsLoading?.() ?? false);
	const optionalContactDetails = $derived(options.optionalContactDetails?.() ?? false);
	const enforceCapacity = $derived(options.enforceCapacity?.() ?? true);
	const remainingSlots = $derived(options.remainingSlots?.());
	const slotId = $derived(options.slotId());
	const selfUserId = $derived(options.profileShortcutUserId?.() ?? options.user?.sub ?? "");
	const profileShortcutUser = $derived(options.profileShortcutUser?.() ?? options.user ?? null);

	const form = createAppForm(() => ({
		defaultValues: {
			players: initialPlayers,
		},
		validators: {
			onChange: getPlayersSchema(initialOptionalContactDetails),
		},
		onSubmit: async ({ value }) => {
			if (optionsLoading || state.incompatiblePlayers.length || state.incompatibleExtras.length || state.overCapacity) return;
			await options.onSubmit({ players: value.players, extras: state.pricedExtras });
		},
	}));

	const players = form.useStore((state) => state.values.players);
	const playerCount = $derived(players.current?.length ?? 0);

	function searchedContractKey(playerId: string) {
		return `${slotId}:${playerId}`;
	}

	function contractsForPlayer(player?: PlayerDraft | null) {
		const searched = player?.userId ? searchedContracts[searchedContractKey(player.userId)] : undefined;
		return searched ?? contracts;
	}

	function playerContracts(index: number, currentPlayers = players.current ?? []) {
		const player = currentPlayers[index];
		const available = contractsForPlayer(player);
		const selected = player?.contractId ?? "";
		const preserved = preservedContracts.find((contract) => String(contract.id) === selected);
		return preserved && !available.some((contract) => contract.id === preserved.id) ? [...available, preserved] : available;
	}

	function otherPlayerUserIds(index: number) {
		return (players.current ?? []).flatMap((player, playerIndex) => (playerIndex !== index && player.userId ? [player.userId] : []));
	}

	function selfAlreadyAdded(index: number) {
		return Boolean(selfUserId) && otherPlayerUserIds(index).includes(selfUserId);
	}

	function contractItems(index: number) {
		return playerContracts(index).map((contract) => ({
			value: String(contract.id),
			label: `${contract.contractName}${contract.description ? ` ${contract.description}` : ""} - R ${contract.price.toFixed(2)}`,
		}));
	}

	const addPlayer = () => {
		const firstContractId = players.current?.[0]?.contractId ?? "";
		const eligible = contracts.some((contract) => String(contract.id) === firstContractId);
		form.setFieldValue("players", (prev) => [...prev, { name: "", cellNo: "", email: "", contractId: eligible ? firstContractId : "" }]);
	};

	const removePlayer = (index: number) => {
		searchPlayerIndex = null;
		manualPlayerIndex = null;
		form.setFieldValue("players", (prev) => prev.filter((_, i) => i !== index));
	};

	const bookForSelf = (index: number) => {
		if (selfAlreadyAdded(index)) return;
		searchPlayerIndex = null;
		manualPlayerIndex = null;
		const profile = profileShortcutUser;
		const availableContracts = contracts;
		form.setFieldValue(`players[${index}]`, (current) => {
			const next = applySelfToPlayer(current, profile, selfUserId);
			return { ...next, contractId: next.contractId || (availableContracts[0] ? String(availableContracts[0].id) : "") };
		});
	};

	const selectSearchPlayer = (index: number, result: SlotSearchPlayerResponse) => {
		if ((players.current ?? []).some((player, playerIndex) => playerIndex !== index && player.userId === result.userId)) return;
		searchedContracts = { ...searchedContracts, [searchedContractKey(result.userId)]: result.contracts };
		searchPlayerIndex = null;
		manualPlayerIndex = null;
		form.setFieldValue(`players[${index}]`, (current) => applySearchResultToPlayer(current, result));
	};

	const openPlayerSearch = (index: number) => {
		manualPlayerIndex = null;
		searchPlayerIndex = index;
	};

	const openManualEntry = (index: number) => {
		searchPlayerIndex = null;
		manualPlayerIndex = index;
	};

	const cancelPlayerSearch = () => {
		searchPlayerIndex = null;
		manualPlayerIndex = null;
	};

	// When the first player picks a contract, fill in any other players that don't
	// have a contract yet. Players that already have a contract are never overridden.
	let lastFirstContractId = $state("");
	$effect(() => {
		const firstContractId = players.current?.[0]?.contractId ?? "";
		if (firstContractId && firstContractId !== lastFirstContractId && contracts.some((contract) => String(contract.id) === firstContractId)) {
			lastFirstContractId = firstContractId;
			form.setFieldValue("players", (prev) => applyFirstPlayerContract(prev));
		}
	});

	const incompatiblePlayers = $derived(
		(players.current ?? []).flatMap((player, index) =>
			player.contractId && !playerContracts(index, players.current ?? []).some((contract) => String(contract.id) === player.contractId) ? [index + 1] : []
		)
	);
	const incompatibleExtras = $derived(availableExtras ? selectedExtras.filter((extra) => !availableExtras.some((option) => option.id === extra.id)) : []);
	const pricedExtras = $derived(
		selectedExtras.map((extra) => ({ ...extra, price: availableExtras?.find((option) => option.id === extra.id)?.price ?? extra.price }))
	);
	const overCapacity = $derived(enforceCapacity && remainingSlots !== undefined && playerCount > remainingSlots);
	const incompletePreview = $derived(optionsLoading || incompatiblePlayers.length > 0 || incompatibleExtras.length > 0);
	const playerPriceItems = $derived(
		(players.current ?? []).map((player, index) => {
			const contract = playerContracts(index, players.current ?? []).find((item) => item.id === Number(player.contractId));
			return {
				index,
				name: player.name.trim(),
				rateLabel: contract ? [contract.contractName, contract.description].filter(Boolean).join(" · ") : "Rate not selected",
				price: contract?.price ?? 0,
			};
		})
	);
	const totalPrice = $derived(
		(players.current ?? [])
			.map((player, index) => playerContracts(index, players.current ?? []).find((contract) => contract.id === Number(player.contractId))?.price ?? 0)
			.reduce((sum, price) => sum + price, 0) + getSelectedExtrasTotal(pricedExtras)
	);

	const state = {
		form,
		get contracts() {
			return contracts;
		},
		get preservedContracts() {
			return preservedContracts;
		},
		get availableExtras() {
			return availableExtras;
		},
		get optionalContactDetails() {
			return optionalContactDetails;
		},
		get optionsLoading() {
			return optionsLoading;
		},
		get enforceCapacity() {
			return enforceCapacity;
		},
		get remainingSlots() {
			return remainingSlots;
		},
		get slotId() {
			return slotId;
		},
		get selfUserId() {
			return selfUserId;
		},
		get profileShortcutUser() {
			return profileShortcutUser;
		},
		get selectedExtras() {
			return selectedExtras;
		},
		set selectedExtras(value: Array<SelectedExtra>) {
			selectedExtras = value;
		},
		get players() {
			return players;
		},
		get playerCount() {
			return playerCount;
		},
		get searchPlayerIndex() {
			return searchPlayerIndex;
		},
		get manualPlayerIndex() {
			return manualPlayerIndex;
		},
		get incompatiblePlayers() {
			return incompatiblePlayers;
		},
		get incompatibleExtras() {
			return incompatibleExtras;
		},
		get pricedExtras() {
			return pricedExtras;
		},
		get overCapacity() {
			return overCapacity;
		},
		get incompletePreview() {
			return incompletePreview;
		},
		get playerPriceItems() {
			return playerPriceItems;
		},
		get totalPrice() {
			return totalPrice;
		},
		addPlayer,
		removePlayer,
		bookForSelf,
		selectSearchPlayer,
		openPlayerSearch,
		openManualEntry,
		cancelPlayerSearch,
		playerContracts,
		contractItems,
		otherPlayerUserIds,
		selfAlreadyAdded,
		isEmptyPlayer,
	};

	return state;
}

export type BookingFormState = ReturnType<typeof createBookingFormState>;

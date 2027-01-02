<script lang="ts">
	import { QueryClientProvider } from "@tanstack/svelte-query";
	import WalletVouchers from "../wallet-vouchers.svelte";
	import { createTestQueryClient } from "./query-client.js";
	const client = createTestQueryClient();
</script>

<QueryClientProvider {client}><WalletVouchers /></QueryClientProvider>

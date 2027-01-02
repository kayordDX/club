---
name: tanstack-form
description: Build Svelte forms with TanStack Form, Zod validation, and API error handling in the Club client.
---

# TanStack Form

Use `createAppForm` from `#lib/components/Form/index.js` for client forms. It wraps `@tanstack/svelte-form` with `@kayord/ui` field components and Zod validation. Use it for route pages, dialogs, and shared form components; plain search/filter inputs can stay ordinary `<form>` markup.

## Components and schemas

- `#lib/components/Form/index.js` exports `Form`, `FieldError`, `isInvalid`, `createAppForm`, `useFieldContext`, and `useFormContext`. Registered field components are `field.Input` and `field.Select`.
- Wrap markup in `<Form {form}>`, then use `<form.AppField name="...">` with `{#snippet children(field)}<field.Input label="..." />{/snippet}`. The field components handle labels, `id`, `aria-invalid`, blur/change handlers, and `FieldError`. Wrap dialogs and forms with the `Form` component so submit handling and context work.
- Define and reuse feature-owned Zod schemas in feature files such as [`#lib/booking/schema.ts`](../../../client/src/lib/booking/schema.ts) (`playersSchema`, `getPlayersSchema`, inferred types). Local one-off schemas can live beside the component, as in [`forgot/+page.svelte`](<../../../client/src/routes/(public)/(auth)/forgot/+page.svelte>) and [`TwoFactor.svelte`](<../../../client/src/routes/(protected)/settings/profile/TwoFactor.svelte>). Do not edit generated files.
- Generated Zod schemas in `#lib/server/api/schemas/` are **server-only**; do not import them into browser components. Browser types/enums come from `#lib/api/generated/api.schemas.js` or `#lib/api/index.js`; call the API through `#lib/api/remote/*.remote.ts` commands/queries.

## Lifecycle and error handling

Create the form from a getter function:

```ts
const form = createAppForm(() => ({
	defaultValues: { name: "" },
	validators: {
		onChange: schema,
		onSubmit: ({ value }) => validate(value),
	},
	onSubmit: async ({ value }) => {
		saveError = "";
		try {
			await save(value);
			onSuccess();
		} catch (error) {
			saveError = getError(error).message;
		}
	},
}));
```

- `validators.onChange` runs as values change; `validators.onSubmit` runs before submission and should return a message/error for cross-field or submission-only checks (see [`admin-voucher-form.svelte`](../../../client/src/lib/components/admin-voucher-form.svelte)).
- Await the remote command in `onSubmit`. Use `getError` from `#lib/types.js` to normalize API/Error/unknown failures into `{ statusCode, message, summary, errors }`; render a form-level error with `role="alert"` and surface `getError(error).errors` when field-level messages are needed.
- Preserve entered values after a failed submit. Clear stale form errors at the start of a submit. Close a dialog, reset, navigate, or run a success callback only after the awaited operation succeeds.
- Keep pending state active until the whole operation finishes. `Submit` disables while `isSubmitting`; for external busy props or callbacks that can be triggered twice, disable controls and guard submission (`if (busy || submitting) return`, see [`voucher-send.svelte`](../../../client/src/lib/components/voucher-send.svelte) and [`payment-amount-form.svelte`](../../../client/src/lib/components/payment-amount-form.svelte)).
- Use `form.useStore`, `form.Subscribe`, `form.setFieldValue`, `form.pushFieldValue`, and `form.removeFieldValue` for dynamic arrays and reactive values; see [`booking-form-state.svelte.ts`](../../../client/src/lib/components/booking/booking-form-state.svelte.ts) and [`admin-contract-vouchers.svelte`](../../../client/src/lib/components/admin-contract-vouchers.svelte).
- For custom controls, wire `@kayord/ui` `Field.Field`/`Field.Label`, `id={field.name}`, `aria-invalid={isInvalid(field)}`, `value`, `oninput`/`onValueChange`, `onblur={() => field.handleBlur()}`, and `<FieldError {field} />` as in `TwoFactor.svelte`. `isInvalid` means touched and invalid; `FieldError` shows errors after touch and a validating hint.

## Tests

Colocate browser component tests as `ComponentName.svelte.test.ts` (or route `page.svelte.test.ts`) using `vitest-browser-svelte` and `page` from `vitest/browser`. Cover invalid input not being submitted, save rejection preserving values and showing an error, duplicate submission disabled while pending, and successful completion. Mock remote functions with the shared helpers in [`test-utils.ts`](../../../client/src/lib/components/testing/test-utils.ts) (`remoteQuery`, `pendingRemoteQuery`, `createDeferred`) and wrap query-using components with harnesses that use `createTestQueryClient` from [`query-client.ts`](../../../client/src/lib/components/testing/query-client.ts). Prior art: [`admin-voucher-form.svelte.test.ts`](../../../client/src/lib/components/admin-voucher-form.svelte.test.ts), [`voucher-send.svelte.test.ts`](../../../client/src/lib/components/voucher-send.svelte.test.ts), [`payment-amount-form.svelte.test.ts`](../../../client/src/lib/components/payment-amount-form.svelte.test.ts), and schema tests beside the schema ([`schema.test.ts`](../../../client/src/lib/booking/schema.test.ts)).

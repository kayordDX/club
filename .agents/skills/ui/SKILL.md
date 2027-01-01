---
name: ui
description: >
    Use this skill when building UI using @kayord/ui (shadcn-svelte) components — buttons, dialogs,
    sheets, popovers, dropdowns, tooltips, forms, inputs, or selects. Covers import patterns,
    trigger snippets, child snippet composition, and the cn utility. Apply when adding or
    customizing any @kayord/ui / shadcn-svelte component in the frontend.
---

# @kayord/ui shadcn-svelte Components

> **Documentation:** [github](https://github.com/kayordDX/ui) based on [shadcn-svelte.com](https://www.shadcn-svelte.com/)

Use @kayord/ui shadcn-svelte components (bits-ui) for UI. Import with namespace pattern.

## Adding New Components (Quick Start)

There are two ways to "add" a component:

### 1. Use an @kayord/ui component — no install needed

All components ship in the `@kayord/ui` npm package; there is **no `shadcn add` step** and nothing to install.

1. **Find the component** — see what's available and its variants:
   - `client/node_modules/@kayord/ui/dist/components/ui/<name>/` — check `variant`/`default` defs here (AGENTS.md rule)
   - <https://github.com/kayordDX/ui> (docs based on <https://www.shadcn-svelte.com/>)
2. **Import it** from the package in one line:

```svelte
<script lang="ts">
    import { Dialog, Button, Card, Sheet, Popover, DropdownMenu, Tooltip, Input, Badge } from "@kayord/ui";
</script>
```

3. **Use sub-components** via dot notation: `<Dialog.Root>`, `<Dialog.Content>`, `<Dialog.Footer>`, `<Card.Header>`, etc.

### 2. Create a new custom component (project-specific UI)

For UI not covered by @kayord/ui, create a custom component:

1. **Create the file** at `client/src/lib/components/<component-name>.svelte` (kebab-case; use a folder like `Form/` or `Header/` for compound components with an `index.ts`)
2. **Use Svelte 5 runes** — `$props`, `$state`, `$derived`, `$effect` (see `svelte-core-bestpractices`; run `svelte-autofixer` before returning code)
3. **Compose @kayord/ui primitives inside** — build from `Button`/`Card`/`Input` etc. rather than re-styling raw elements
4. **Add a colocated unit test** `ComponentName.svelte.test.ts` in the same folder
5. **Export it** from `client/src/lib/components/index.ts` if shared across routes
6. **Run quality gates**: run `mise run check` from the repo root (or `mise run check:client` for the full frontend suite).

## Import Pattern

```svelte
<script lang="ts">
    import { Dialog } from "@kayord/ui";
    import { DropdownMenu } from "@kayord/ui";
    import { Tooltip } from "@kayord/ui";
    import { Button } from "@kayord/ui";
    import { Input } from "@kayord/ui";
    import { Card } from "@kayord/ui";

    // Or combine them all in a single import:
    import { Dialog, Button, Card } from "@kayord/ui";
</script>
```

## Card Example

```svelte
<Card.Root>
  <Card.Header>
    <Card.Title>Card Title</Card.Title>
    <Card.Description>Card Description</Card.Description>
  </Card.Header>
  <Card.Content>
    <p>Card Content</p>
  </Card.Content>
  <Card.Footer>
    <p>Card Footer</p>
  </Card.Footer>
</Card.Root>
```

## Trigger Components - Child Snippet Pattern

When using trigger components with custom elements like Button, **always use the `child` snippet pattern**:

```svelte
<!-- ✅ Correct: Single tab stop, proper accessibility -->
<Tooltip.Root>
    <Tooltip.Trigger>
        {#snippet child({ props })}
            <Button {...props} variant="ghost" size="icon">
                <Icon />
            </Button>
        {/snippet}
    </Tooltip.Trigger>
    <Tooltip.Content>Tooltip text</Tooltip.Content>
</Tooltip.Root>
```

### Why This Pattern?

- **Single Tab Stop**: Creates only one focusable element
- **Proper Props Delegation**: ARIA attributes pass through correctly
- **Accessibility**: Maintains keyboard navigation
- **Official Pattern**: Documented shadcn-svelte/bits-ui pattern

### Wrong Patterns

```svelte
<!-- ❌ Wrong: Creates two focusable elements (double-tab issue) -->
<Tooltip.Trigger>
    <Button>Content</Button>
</Tooltip.Trigger>

<!-- ❌ Wrong: Manual styling replicates button styles -->
<Tooltip.Trigger class="hover:bg-accent inline-flex...">
    <Icon />
</Tooltip.Trigger>
```

### Apply to All Triggers

```svelte
<!-- DropdownMenu -->
<DropdownMenu.Trigger>
    {#snippet child({ props })}
        <Button {...props} variant="outline">
            Open Menu
            <ChevronDown />
        </Button>
    {/snippet}
</DropdownMenu.Trigger>

<!-- Popover -->
<Popover.Trigger>
    {#snippet child({ props })}
        <Button {...props} variant="outline" class="w-70">
            Select Date
            <CalendarIcon />
        </Button>
    {/snippet}
</Popover.Trigger>

<!-- Dialog -->
<Dialog.Trigger>
    {#snippet child({ props })}
        <Button {...props}>Open Dialog</Button>
    {/snippet}
</Dialog.Trigger>
```

## Dialog Pattern

```svelte
<script lang="ts">
    import * as Dialog from '$comp/ui/dialog';
    import { Button } from '$comp/ui/button';

    let openCreateDialog = $state(false);
</script>

<Button onclick={() => (openCreateDialog = true)}>Create</Button>

{#if openCreateDialog}
    <Dialog.Root bind:open={openCreateDialog}>
        <Dialog.Content>
            <Dialog.Header>
                <Dialog.Title>Create Organization</Dialog.Title>
                <Dialog.Description>
                    Add a new organization to your account.
                </Dialog.Description>
            </Dialog.Header>

            <!-- Form content -->

            <Dialog.Footer>
                <Button variant="outline" onclick={() => (openCreateDialog = false)}>
                    Cancel
                </Button>
                <Button type="submit">Create</Button>
            </Dialog.Footer>
        </Dialog.Content>
    </Dialog.Root>
{/if}
```

## Dialog Naming Convention

- Use `open[ComponentName]Dialog` pattern
- Avoid generic names like `showDialog` or `isOpen`

```svelte
<script lang="ts">
    let openSuspendOrganizationDialog = $state(false);
    let openMarkStackDiscardedDialog = $state(false);
    let openInviteUserDialog = $state(false);
</script>
```

## DropdownMenu with Options

```svelte
<script lang="ts">
    import * as DropdownMenu from '$comp/ui/dropdown-menu';
    import { statusOptions } from './options';
</script>

<DropdownMenu.Root>
    <DropdownMenu.Trigger>
        {#snippet child({ props })}
            <Button {...props} variant="outline">
                Select Status
            </Button>
        {/snippet}
    </DropdownMenu.Trigger>
    <DropdownMenu.Content>
        {#each statusOptions as option}
            <DropdownMenu.Item onclick={() => handleSelect(option.value)}>
                {option.label}
            </DropdownMenu.Item>
        {/each}
    </DropdownMenu.Content>
</DropdownMenu.Root>
```

## Options File Pattern

```typescript
// options.ts
import type { DropdownItem } from "$shared/types";

export enum Status {
    Active = "active",
    Inactive = "inactive",
    Pending = "pending",
}

export const statusOptions: DropdownItem<Status>[] = [
    { value: Status.Active, label: "Active" },
    { value: Status.Inactive, label: "Inactive" },
    { value: Status.Pending, label: "Pending" },
];
```

## Sheet (Slide-out Panel)

```svelte
<Sheet.Root bind:open={openFiltersSheet}>
    <Sheet.Content side="right">
        <Sheet.Header>
            <Sheet.Title>Filters</Sheet.Title>
        </Sheet.Header>

        <!-- Filter controls -->

        <Sheet.Footer>
            <Button onclick={applyFilters}>Apply</Button>
        </Sheet.Footer>
    </Sheet.Content>
</Sheet.Root>
```

## Class Merging with Array Syntax

Use Svelte array syntax for conditional classes (NOT cn utility):

```svelte
<!-- ✅ Preferred: Array syntax -->
<Button class={['w-full', isActive && 'bg-primary']}>
    Click me
</Button>

<div class={['flex items-center', expanded && 'bg-muted', className]}>
    Content
</div>

<!-- ❌ Avoid: cn utility (older pattern) -->
<Button class={cn('w-full', isActive && 'bg-primary')}>
```

## Navigation Preference

Prefer `href` navigation over `onclick`/`goto`:

```svelte
<!-- ✅ Preferred: Native navigation -->
<Button href="/organizations/new">Create</Button>

<!-- Use onclick only when navigation logic required -->
<Button onclick={async () => {
    await saveData();
    goto('/success');
}}>
    Save and Continue
</Button>
```

## Design Principles

- **Keep it simple** - Avoid unnecessary visual complexity or feature bloat
- **Use semantic Tailwind CSS** - Leverage utility classes for layout and styling
- **Maintain accessibility** - Ensure keyboard navigation and ARIA attributes work correctly
- **Responsive first** - Design for mobile, then enhance for larger screens

## Date Picker

Use `Calendar` from `@kayord/ui/calendar` inside a `Popover` for single-date inputs. Store the selected value as `CalendarDate` from `@internationalized/date`, not a native date string or `Date`.

```svelte
<script lang="ts">
    import { type CalendarDate, DateFormatter, getLocalTimeZone, today } from "@internationalized/date";
    import { Calendar as DatePickerCalendar } from "@kayord/ui/calendar";
    import { Button, Input, Popover } from "@kayord/ui";
    import { CalendarIcon } from "@lucide/svelte";

    const dateFormatter = new DateFormatter("en-ZA", { dateStyle: "medium" });
    let selectedDate = $state<CalendarDate>(today(getLocalTimeZone()));
    let datePickerOpen = $state(false);
</script>

<Popover.Root bind:open={datePickerOpen}>
    <div class="relative">
        <Input value={dateFormatter.format(selectedDate.toDate(getLocalTimeZone()))} readonly class="pr-9" />
        <Popover.Trigger>
            {#snippet child({ props })}
                <Button {...props} type="button" variant="ghost" size="icon" class="absolute end-1 top-1/2 size-7 -translate-y-1/2">
                    <CalendarIcon class="size-3.5" />
                    <span class="sr-only">Select date</span>
                </Button>
            {/snippet}
        </Popover.Trigger>
    </div>
    <Popover.Content class="w-auto overflow-hidden p-0" align="start">
        <DatePickerCalendar bind:value={selectedDate} type="single" onValueChange={() => (datePickerOpen = false)} captionLayout="dropdown" />
    </Popover.Content>
</Popover.Root>
```

For an API `DateTime` field that represents a date rather than a timestamp, serialize without a local-time-zone shift:

```ts
const toApiDate = (date: CalendarDate) => `${date.toString()}T00:00:00.000Z`;
```

To initialize from an API ISO string, use `parseDate(iso.slice(0, 10))`. Use `CalendarDate.add({ months })` for calendar-safe month offsets.

## Form Patterns

### Search Input with Button

```svelte
<form onsubmit={handleSearch}>
    <div class="relative">
        <SearchIcon class="absolute left-4 top-1/2 h-5 w-5 -translate-y-1/2" />
        <Input
            type="text"
            placeholder="Search..."
            bind:value={searchQuery}
            class="pl-12"
        />
        <Button type="submit" class="absolute right-2 top-1/2 -translate-y-1/2">
            Search
        </Button>
    </div>
</form>
```

## Dropdowns

Use `Select` from `@kayord/ui` for new dropdowns instead of native `<select>`. The installed version has no `Select.Value`: render the selected label directly inside `Select.Trigger`. See `$lib/components/Form/Select.svelte` for TanStack Form integration and string-to-number option mapping.

In browser tests, click the labelled trigger (a button in this version, not a `combobox`), then click `getByRole("option", { name: "...", exact: true })`. `selectOptions()` only works for native selects.

## API Data Fetching

Browser calls use SvelteKit remote functions from `$lib/api/remote/*.remote.ts`, backed by generated server transports. `$lib/api/generated/` supplies types/enums; it does **not** export generated TanStack query hooks. See the [API skill](../api/SKILL.md#api-client-generation) for the generation pipeline.

Use the admin bookings page as the existing `createQuery` + remote-function example. When using `createMutation`, wrap the remote command as `mutationFn: (variables) => command(variables)` rather than forwarding TanStack's second context argument.

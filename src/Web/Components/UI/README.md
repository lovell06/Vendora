# Shared UI

Reusable presentation components for Vendora features, built on MudBlazor 9.12.0 as specified in [Vendora.Web.csproj](../../Vendora.Web.csproj). Pages/features own data access, authorization, requests, and business behavior.

## Usage

Look for a suitable component below before creating another. Components used by only one feature should remain in that feature; for example, `ProductGallery` belongs to Products.

## Component catalog

| Group | Components | Responsibility |
| --- | --- | --- |
| Branding | `BrandLink`, `AppIcon`, `AppIcons` | Logo link that follows the theme, and the icon set (Material Symbols Rounded, 24px) |
| Shapes | `ShapePhoto`, `ShapeKind`, `BrandTone`, `CategoryStyle` | A photo or icon on a brand shape, and the shape and colors that mark a category |
| Buttons | `AppButton`, `ButtonVariant` | Actions and links, with disabled and busy states |
| Forms | `AppTextField`, `QuantitySelector`, `SearchField`, `FieldRules` | Validated inputs, integer quantity selection, and a search box that waits until typing stops |
| Feedback | `EmptyState`, `ErrorState`, `StatusPage`, `InlineFeedback`, `ConnectionAlert`, `SessionExpiryBanner`, `ConfirmDialog` | Empty, error, and status screens, messages, and a question before an action |
| Navigation | `StoreHeader`, `AccountMenu`, `StoreBottomNav`, `StoreFooter`, `SkipLink`, `BackToTop`, `Pager` | The store frame, and the pages of a table |
| Navigation helpers | `ProductsLink`, `LoginLink` | Build links to a product list and to sign-in with a return address |
| Typography | `PageHeading` | An h1 heading and optional eyebrow |
| Catalog | `ProductCard`, `ProductCardSkeleton`, `ProductGrid` | Cards and product grids |

## Forms and buttons

Insert this Razor fragment inside an `EditForm` in a component that already defines `model`, `busy`, and a `Save` handler:

```razor
<DataAnnotationsValidator />
<AppTextField Id="email" Label="Email address" Type="email"
              @bind-Value="model.Email" Autocomplete="email" />
<AppButton Type="submit" Busy="busy" BusyText="Saving…">Save</AppButton>
```

- `AppButton` defaults to `Type="button"`; use `Type="submit"` to submit forms. `Busy` disables the button and can replace its label through `BusyText`. Icon buttons require an accessible name through `aria-label`.
- `AppTextField` forwards the `ValueExpression` supplied by `@bind-Value` to `MudTextField.For`. Use it with `EditForm` and `DataAnnotationsValidator`, and supply a unique `Id`. `RevealPassword` adds a password visibility control; data rules belong to the feature model.
- Additional attributes are merged into MudBlazor's `UserAttributes`; avoid passing that dictionary alongside duplicate attributes.
- MudBlazor fields inside a `MudForm` take their rule through `Validation` (`FieldRules.Required(L["…"])`, or a function that returns the message or null) together with `OnlyValidateIfDirty="true"`; call `ValidateAsync()` before saving. The `Error` parameter is not enough: a field clears it when its value changes.
- `InlineFeedback` accepts `Message`, `Success`, and optional child content. It does not decide whether a business operation succeeded.
- `AppButton` variants are `Primary`, `Tonal`, `Outlined`, `Text`, `Icon`, `Navy`, and `White`; use the last two on a colored background. `Large` makes the button taller, `StartIcon` adds an icon, and `Href` turns it into a link.
- Take icons from `AppIcons` (`<MudIcon Icon="@AppIcons.Search" aria-hidden="true" />`). Accessible names belong to the containing control.

## Product cards and grids

[ProductCard.razor](Catalog/ProductCard.razor) requires `Name` and `PriceText`; the feature formats prices before passing them in. Optional parameters are `Category`, `Style` (from `CategoryStyle.For(categoryId)`), `ImageUrl`, `ImageIsCutout`, `ImageAlt`, `DetailsHref`, `InStock`, `Featured` (the large first card), `Busy`, and `OnAddToCart`.

Missing/broken images display a fallback; changing `ImageUrl` resets the error state. `InStock` is nullable: unknown availability does not produce an out-of-stock label. The cart button appears only when a callback is supplied. An out-of-stock product shows a label in its place. The feature owns cart requests and result feedback.

Insert this example into a component with a `products` collection exposing the referenced properties:

```razor
<ProductGrid>
    @foreach (var product in products)
    {
        <ProductCard @key="product.Id" Name="@product.Name"
                     PriceText="@product.FormattedPrice"
                     ImageUrl="@product.ImageUrl" ImageIsCutout="product.ImageIsCutout" />
    }
</ProductGrid>
```

Use `@` for string expressions; omitting it passes a literal string. Only supply `DetailsHref` when the route exists. The product name link extends over the image/content, while the cart button retains its separate action. CSS provides hover/press feedback and reduces motion according to `prefers-reduced-motion`.

`ProductGrid` shows two columns on phones and up to four on wide screens. Cards reserve square image space to keep the layout stable during loading.

## Quantity selection

[QuantitySelector.razor](Forms/QuantitySelector.razor) accepts `Value`/`ValueChanged`, `Min` (default 1), `Max` (99), `Step` (1), `Label`, `Id`, `Disabled`, `Busy`, and `Class`.

Example for a component with an integer variable named `quantity`:

```razor
<QuantitySelector @bind-Value="quantity" Min="1" Max="99" />
```

Requirements: `0 <= Min <= Max` and `Step > 0`. Out-of-range values are clamped for display/on commit; the feature must keep its bound state valid. Increment/decrement buttons use `Step`; direct input accepts integers within the range. Empty/invalid input restores the previous quantity. Controls disable at their limits, while disabled/busy, or while a callback is pending. Stock limits and persistence belong to the feature.

## Providers, themes, and CSS

[Program.cs](../../Program.cs) registers `AddMudServices` and `ThemeState`. [App.razor](../App.razor) renders `Routes`/`HeadOutlet` in Interactive Server mode; [Routes.razor](../Routes.razor) contains one [AppProviders](../Theming/AppProviders.razor) instance with theme, popover, dialog, snackbar, and `BackToTop` components.

Keep providers at the shared interactive boundary so all routes share state. `ThemeState` is scoped to the Blazor circuit; `theme.js` applies preferences before Blazor starts and synchronizes system/browser changes. `vendora-theme` stores appearance preferences only.

`VendoraTheme` defines palettes and typography; [app.css](../../wwwroot/app.css) contains semantic color roles and shared styles. Feature CSS isolation handles feature composition; use a scoped parent and `::deep` to target component descendants from isolated CSS.

Change a color in both `app.css` and `VendoraTheme`: MudBlazor needs its palette in C#. Roboto Flex has a [separate font license](../../wwwroot/fonts/roboto-flex/LICENSE.txt).

## Navigation and status pages

`BrandLink` targets `/`; `SkipLink` should target a focusable main region. `ConnectionAlert` uses the ID `blazor-error-ui` and appears once per layout. Headers use sticky positioning; `BackToTop` appears after 480px of scrolling.

`StatusPage` renders only a title, description, picture or icon, and recovery link. The `NotFound`, `Error`, and ProductDetails pages set HTTP status codes when the server response has not started; response codes belong to the coordinating page, not the presentation component.

## Verification when making changes

Build using the [Web instructions](../../README.md#verification-when-making-changes). Manually check valid/invalid forms, busy states, keyboard operation, accessible labels, themes, image failures, unknown/out-of-stock availability, quantity limits, dialogs, and compact/wide layouts. Verify business behavior separately in the calling feature.

[Web](../../README.md) · [Home](../../Features/Home/README.md) · [Products](../../Features/Products/README.md) · [Authentication](../../Features/Authentication/README.md).

## Design tokens

Tokens live in `wwwroot/app.css`. Each theme-dependent color is written once as `light-dark(light, dark)`, and `theme.js` sets `data-theme`. Do not write hex values in `.razor` or `.razor.css`.

| Group | Tokens |
| --- | --- |
| Brand color (the same in both themes) | `--brand-blue/orange/yellow/navy/sky/peach` with `--on-brand-*`; the classes `tone-*` (a shape) and `field-*` (a background) apply them |
| Semantic color | `--md-primary`, `--md-surface`, `--md-surface-container*`, `--md-surface-overlay`, `--md-on-surface`, `--md-outline`, `--md-error`, `--md-success`, `--md-warning`, `--md-inverse-*`, `--md-scrim`, each with its `on-` and `-container` pairs |
| Type | `--type-display/display-small/headline/title-large/title/section/body/table/label/supporting/caption`, `--heading-stretch`, `--heading-weight`; classes `.text-display` … `.text-small`, `.tabular` |
| Space | `--space-1…8` = 4, 8, 12, 16, 24, 32, 48, 64 px, `--section-gap`, `--grid-gap` |
| Shape | `--shape-xs/small/medium/large/extra-large/full`, `--polygon-*` (from `shapes.js`) |
| Layout | `--layout-content-max`, `--layout-gutter`, `--layout-header-height`, `--layout-bottom-nav-height`, `--layout-rail-width`. The phone layout starts below 840px |
| Motion | `--motion-fast/medium/smooth/enter/leave`, `--motion-ease`, `--motion-ease-leave`, `--ease-spring` |

### Motion

- Everything that opens has a matching way to close. Panels made with the `popover` attribute do this in CSS (`.menu-panel`). MudBlazor removes dialogs, menus, and snackbars at once, so `motion.js` shows the removed element again for a moment and plays the opening motion backwards.
- Moving color is used in a few places: `.aurora` (large areas) and the bands on buttons and the selected filter chip. Forms, tables, and the admin area stay still apart from their buttons.
- `prefers-reduced-motion` turns off all motion. The account menu can stop the moving backgrounds alone.

### Contrast (WCAG AA needs 4.5:1)

| Text / background | Light | Dark |
| --- | --- | --- |
| On primary / primary | 5.17 | 7.72 |
| Primary / surface | 5.17 | 10.93 |
| Primary / surface container low | 4.81 | 10.12 |
| On primary container / primary container | 13.25 | 7.20 |
| On secondary container / secondary container | 10.23 | 7.27 |
| On surface variant / surface | 9.37 | 10.92 |
| On surface variant / surface container | 8.28 | 9.67 |
| Error / surface | 6.54 | 10.93 |
| On error / error | 6.54 | 7.72 |
| On error container / error container | 12.77 | 7.17 |
| On success container / success container | 10.33 | 7.88 |
| On warning container / warning container | 10.13 | 7.29 |
| Inverse on surface / inverse surface | 11.93 | 10.22 |
| On brand blue / brand blue | 5.17 | 5.17 |
| On brand orange / brand orange | 6.00 | 6.00 |
| On brand yellow / brand yellow | 11.00 | 11.00 |
| On brand navy / brand navy | 15.93 | 15.93 |
| On brand sky / brand sky | 10.11 | 10.11 |
| On brand peach / brand peach | 10.06 | 10.06 |

## Shared classes

| Class | Use |
| --- | --- |
| `.card`, `.card-header` | A panel, and its title row with actions |
| `.tag` with `--primary/secondary/success/warning/error` | A short state, such as "Out of stock" |
| `.filter-chip` in `.filter-chips` | Filters; the active one has `aria-pressed="true"` |
| `.options`, `.options--list`, `.option`, `.option--radio`, `.option--off` | Radio tiles or a list of actions; `--list` puts them below each other, `--radio` shows the radio itself for tiles that hold text, `--off` fades one that cannot be bought |
| `.data-table` | A table that turns into cards on phones |
| `.form-columns` | A form with a narrow side column on wide screens |
| `.side-panel` | A dialog that slides in from the right |

Use `ShapePhoto` for every product photo. Pass the selected URL and its `Cutout` flag together, even on small thumbnails. A cutout keeps its transparent edges over the category shape. An original uses a rounded frame. `Plain` omits the shape for compact rows and thumbnails. The file extension alone cannot tell you which layout to use.

Product summaries supply `ImageUrl` and `ImageIsCutout`. In product details, call `ImageOf` once for the variant and use the returned photo's `Url` and `IsCutout`. Managed photos also expose `OriginalUrl` and `CutoutUrl` for the [admin comparison dialog](../../Features/Admin/Products/Shared/PhotoDisplayDialog.razor). `ShowAsCutout` handles transparent originals in admin previews.

## Feedback components

| Component | Use |
| --- | --- |
| `EmptyState` | Icon or picture on a shape, title, description, optional action as child content; `Page` makes it fill a page |
| `ErrorState` | Error message and a "Try again" button when `OnRetry` is set; `Page` makes it fill a page |
| `ConfirmDialog` | Opened with `await Dialogs.ConfirmAsync(title, text, confirmText)`, which returns true when the user agrees. Focus starts on Cancel and Esc closes it; `danger` makes the button red |
| `SessionExpiryBanner` | Warns in the last 5 minutes of the session; at expiry signs out and goes to `/login?returnUrl=…` |

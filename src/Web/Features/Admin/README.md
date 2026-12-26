# Admin (Vendora Admin)

The back office lives in Vendora.Web at `/admin`. Only `Admin` and `Employee` accounts can enter (see `_Imports.razor`). Signed-out visitors are sent to `/login` with a `returnUrl`. Products, categories, and stock are for `Admin` only: their `_Imports.razor` files ask for that role, and the APIs enforce it with their own policies. Employees see the overview, and later the orders.

## Screens

| Route | Content |
| --- | --- |
| `/admin` | Overview with a card for each area |
| `/admin/categories` | List, add, rename, delete, restore. The API cannot list deleted categories, so a deleted one can be restored until the page is left |
| `/admin/products?state=…&categoryId=…&search=…` | All products by state, with their numbers; hide, show, discontinue, sell again, delete, and restore |
| `/admin/products/new` | A new product with its variants and photos. Afterwards the stock page of that product opens |
| `/admin/products/{id}` | Information, prices, variants, photos, and state of a product. Information and prices are saved with the button, everything else at once |
| `/admin/inventory?sku=…&low=…&product=…` | Stock of every variant; adjust it with a reason, and see the history |

## How the stock page works

- Inventory creates the stock of a new variant when it receives an event, so it can be a few seconds late. With `?product={id}`, the page lists the variants from Catalog, shows the ones without stock as "Preparing…", and asks again every 2 seconds, up to 15 times. After that a button tries again.
- Adjusting sends a change (+10, −2), not a new total. When the numbers changed in the meantime (409, or not enough stock), the dialog loads the new ones and keeps what was typed.
- When the server gives no clear answer, the change may have been saved. The dialog then says whether the stock has changed, so that nobody adds it twice.
- Inventory knows only IDs and SKUs: names come from `POST /api/products/batch`, photos from one request for each product. The history has only account IDs, so it says "you", "another admin", or "the system".

## Photos

[ProductPhotoGrid](Products/Shared/ProductPhotoGrid.razor) accepts 1 to 10 JPG, PNG or WebP photos of up to 5 MB each. The first photo is the main one. Drag a photo or use its menu to reorder it. Keep each `.photo-tile` directly inside `.photo-grid` for the drag handler.

**New product.** The circuit keeps the originals in [ProductDraft](Products/Create/ProductDraft.cs), with a 25 MB total limit on originals. [CutoutQueue](Products/Shared/CutoutQueue.cs) sends one photo at a time to `POST /api/products/images/cutout`. A WebP result of up to 1 MB is selected by default. A 204 means the original PNG or WebP is already transparent. The browser gets the preview bytes once through a stream and shares the object URL across the grid and dialog. Removing a photo or leaving the page cancels pending work and releases the URL. Returning after session expiry rebuilds previews from the draft and restarts unfinished work.

Use the photo button or menu to compare versions on the category shape. The dialog never opens automatically. A failed attempt leaves the original usable and offers **Try again**. If processing is still underway, **Create product** offers to wait and create automatically or use originals for the remaining photos. Closing the prompt cancels creation.

The request pairs each `Cutouts` file with a zero-based `CutoutImageIndexes` value in the final order of `Images`. It repeats `DisplayCutoutIndexes` for selected cutouts, including transparent originals that have no separate file. Keeping the original still saves an available cutout for later.

**Existing product.** Adding a photo saves the original immediately. The page queues the returned image ID for `POST /api/products/{id}/images/{imageId}/cutout`. The menu also offers background removal for earlier photos. A badge and a **Choose** snackbar action announce a new cutout. Only a confirmed change sends `PUT /api/products/{id}/images/{imageId}/display`. The two URLs may be identical for a transparent original. The display flag still controls how the store frames it. Changes reload the product while keeping unsaved information and prices.

To verify, try reordering and deleting photos while processing, a transparent PNG, a failed request and retry, both choices when creating early, and switching an existing photo back to the original. Check the result in the storefront and confirm that a deleted product has no photo actions.

## Undo and confirmation

Hide, show, discontinue, sell again, delete, and restore run at once and offer Undo ([ProductActions](Products/Shared/ProductActions.cs)). Removing a variant or a photo cannot be undone, so it asks first.

## Shared parts (`Shared/`)

`AdminLayout` (menu on the left; below 840px it becomes a panel opened from the page header), `AdminPageHeader` (menu button, back link, title, actions), `ConfirmDialog` + `ConfirmAsync` (focus starts on Cancel, Esc closes), `TableSkeleton`, `UnsavedChangesGuard`.
Tables use the class `.data-table` from `app.css`: on phones every row becomes a card, and `data-label` names the numbers.

`@layout AdminLayout` is set in the `_Imports.razor` of each page folder (`Dashboard`, `Categories`, `Products`, `Inventory`), not in `Admin/_Imports.razor`: there it would also apply to `AdminLayout` itself, which then wraps itself forever.

## API calls

[AdminGatewayClient](../../Gateway/Admin/AdminGatewayClient.cs). Failures come back as an `ApiResult` with `Status` and `Code`; nothing throws.

Web has no HTTP authentication scheme (the session lives in `ProtectedSessionStorage`). `PassThroughAuthorizationResultHandler` lets requests through the middleware and `AuthorizeRouteView` enforces roles when the page renders.

UI permissions are only a convenience. The real gate is the policy on each service API.

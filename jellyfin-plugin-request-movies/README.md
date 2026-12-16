# Jellyfin Request Movies

A plugin for Jellyfin 10.11 and 12.4. Use a shared request list without an external service, or search and request
movies and TV series through **Seerr**, with quality selection and status tracking in Jellyfin.

The releases include separate packages for Jellyfin 10.11 (`targetAbi` 10.11.0, .NET 9) and Jellyfin 12.4
(`targetAbi` 12.4.0, .NET 10). Both packages use the same plugin version.

Jellyfin plugin repository:
https://raw.githubusercontent.com/JorritRomijn/Movie-request/main/jellyfin-plugin-request-movies/manifest.json
(Dashboard > Plugins > Repositories > Add)

## Features

- **Shared request list**: available to signed-in users from the Jellyfin Web side menu and, when installed,
  directly below Jellyfin Enhanced in the profile menu.
- **Search integration**: matching shared requests appear alongside Jellyfin Web search results, with category, completion, and voting details.
- **Categories**: Movie, TV Series, Book, and Audiobook.
- **Duplicate requests**: submitting an existing active request adds one vote instead of creating a duplicate. Requesters
  cannot vote for their own items. Matching is scoped to the category.
- **Request voting**: users can add or remove one vote per item. The list is ordered by vote count.
- **Completion tracking**: administrators can mark requests as completed or remove them. IMDb movie and TV series
  requests are marked completed when the matching IMDb ID appears in the Jellyfin library.
- **Seerr search**: show items available through Seerr but missing from the Jellyfin library.
- **IMDb TV series search**: search IMDb's official title dataset alongside Seerr. The compressed dataset is streamed
  and only a compact index of non-adult TV series is stored. The index is refreshed during search when it is more than
  one day old. The current download is about 230 MB; the local index is estimated at 20–40 MB, with up to 40–80 MB of
  temporary space while updating. IMDb dataset terms restrict use to personal, non-commercial purposes.
- **Manual requests**: add a searched title to the shared list and optionally include its IMDb link. The plugin does
  not scrape IMDb.
- **Seerr requests**: request movies and TV series, select 1080p or 4K, choose seasons, and avoid TMDB ID duplicates.
- **Accurate availability**: Jellyfin only marks media as available after it is present in the library. Media that
  Seerr reports as available but Jellyfin has not indexed is shown as awaiting library indexing; a controlled library
  refresh is triggered.
- **Permissions and reporting**: administrators can disable requests per user or suspend new requests globally.
  Reports from media pages are sent to Seerr as issues.
- **Quotas and approval**: managed by Seerr, with clear rejection messages in Jellyfin.

## Web interface

The plugin automatically loads its client script when Jellyfin serves the Web app. No manual changes to Jellyfin's
`index.html` are required. If you are upgrading from a version that required the legacy web loader, its existing script
tag is detected and will not be duplicated. The custom menu and search integration apply to Jellyfin Web; native
Jellyfin apps do not load server-injected Web scripts.

Older plugin versions can still use the legacy helper script. On a Linux package installation, run it against
`/usr/share/jellyfin/web/index.html`. For Docker, use the `index.html` path in the container or mounted Jellyfin Web
directory. A Jellyfin Web update can replace that file, so older plugin versions may need the helper run again.

After installing or updating the plugin, restart Jellyfin and hard-refresh the browser with Ctrl+F5.

In the plugin settings, enable **Disable Seerr and TMDB integration (text-only mode)** to use only the shared list.
The shared list remains available in either mode. Requests and votes are stored in the Jellyfin plugin data directory.

## Design principles

Business logic and authorization stay on the server. Seerr API keys are never sent to browsers. The interface stays
minimal and does not invent progress percentages or completion times.

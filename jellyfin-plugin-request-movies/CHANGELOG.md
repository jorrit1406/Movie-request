# Changelog

## 1.3.0
- Automatically load the Jellyfin Web client script without requiring a manual `index.html` edit.
- Add the request-list shortcut below Jellyfin Enhanced in the profile menu when present, and show matching requests
  in Jellyfin Web search.
- Add Movie, TV Series, Book, and Audiobook categories to the shared request list.
- Turn duplicate submissions into a single vote on the existing request and prevent requesters from voting for their own items.
- Keep all plugin metadata and user-facing messages in English.

## 1.2.7
- Offer a shared-list request when Seerr has no search result.
- Search the official IMDb dataset for TV series alongside Seerr results.
- Keep only a compact series index and refresh it on search when older than one day; the compressed source is streamed, not stored.
- Automatically mark requests done when their IMDb ID appears in the Jellyfin library.

## 1.2.6
- Detect Jellyfin administrators using the current user's policy so list management controls appear correctly.

## 1.2.3
- Prevent Jellyfin Web from reusing a stale client script that omits shared-list voting controls.
- Update an existing web loader to use a versioned client-script URL.
- Let Jellyfin administrators mark shared-list requests as done and display them in a separate list.

## 1.2.2
- Make the shared request list available from Jellyfin's side menu, regardless of text-only mode.
- Let each signed-in user cast or remove one vote per title; sort the list by vote count.
- Preserve existing list entries and votes in the plugin's server-side data file.
- Translate remaining user-facing errors and Seerr messages to English.

## 1.2.1
- Show the shared request-list item in Jellyfin's side menu for every signed-in user.
- Display a clear message when text-only mode has not been enabled.
- Translate the plugin settings, request-list UI, scheduled task, and user-facing messages to English.

## 1.2.0
- Add a shared text request list without Seerr or TMDB calls.
- Add a Jellyfin side-menu entry for viewing and adding requests; only administrators can remove them.
- Disable Seerr and TMDB features when text-only mode is enabled.

## 12.0.0.1 — Initial release (not tested)
- Server plugin API for search, status, requests, and reports; Seerr client and Jellyfin user mapping.
- Status is calculated on the server; media is only marked available after it appears in the library.
- Availability synchronization uses a scheduled task, an optional Seerr webhook, and controlled library refreshes.
- Includes a client script, configuration page, web loader, and unit tests for pure logic.
- Storage and request quotas are managed by Seerr rather than by the plugin.

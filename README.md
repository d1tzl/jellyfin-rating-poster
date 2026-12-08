# Poster Ratings for Jellyfin

A small gold star and community score in the **bottom-right corner** of movie and series posters.

**Original poster JPGs and PNGs are never modified.** The plugin draws the badge in memory on the image response when a client requests a poster. No library refresh, replacement artwork service, API key, web script injection, or web-file edits are required.

## Install (Jellyfin 10.11.x)

1. Open **Dashboard → Plugins → Repositories → Add**.
2. Name it `Poster Ratings`, and paste this **repository URL**:

   ```text
   https://raw.githubusercontent.com/d1tzl/jellyfin-rating-poster/main/manifest.json
   ```

3. Open the plugin **Catalog**, find **Poster Ratings**, and install it.
4. Restart Jellyfin, then reload your browsing page.

The GitHub repository page itself is not a Jellyfin catalog URL. The manifest is published automatically after the first successful build.

## Behavior

- Uses the item's existing **CommunityRating** (0–10) from Jellyfin. This is commonly TMDb, but depends on your configured metadata providers. The badge deliberately uses a star, rather than incorrectly calling every score an IMDb score.
- Movies and series only. Unrated titles have no badge. Seasons, episodes, backdrops, thumbnails, logos, and media files are left alone.
- Default badge: bottom-right. Plugin settings can switch to bottom-left, disable movies or series independently, or disable all badges.
- Works with clients that request Jellyfin's standard primary-image endpoints, including web, mobile, and TV apps. Clients using external artwork or retaining cached images may need their image cache cleared.
- Keeps a bounded 64 MiB in-memory cache. No decorated poster files are stored by this plugin. Jellyfin and clients still have their normal image caches.
- Rating and setting changes apply when images are re-requested. Uninstalling the plugin and restarting restores undecorated responses; clear stale client images if necessary.
- Image responses are PNG to preserve badge clarity and transparency. Rendering failures fall back to the original image response.

## Compatibility and verification

Built for **Jellyfin 10.11.x / .NET 9**, using Jellyfin's bundled SkiaSharp 3.116.1. No additional DLLs or native libraries need to be installed. Jellyfin 10.10 and 12 are not supported by this build.

Automated tests cover rendering, source-byte preservation, content length/type, conditional requests, changed ratings, error-response preservation, unrated titles, disabled settings, alternate corners, and base URLs. These tests run on Windows locally and Linux in GitHub Actions. A live Jellyfin server/client smoke test is still recommended for your installation.

## Build and release

```sh
dotnet test tests/PosterRatings.Tests -c Release
dotnet publish src/PosterRatings -c Release -o artifacts/build
python scripts/package.py 1.0.0.0
```

GitHub Actions tests the plugin, publishes the ZIP under Releases, and updates `manifest.json` with its Jellyfin-required MD5 checksum. Subsequent releases require increasing `<Version>` in the project. Released assets are not replaced in place.

Manual install: extract the release ZIP to a new folder inside Jellyfin's `plugins` directory, then restart Jellyfin.

## License

GPL-3.0-only. The embedded numeric font is a renamed subset of Lato Bold, licensed under the SIL Open Font License 1.1; see `src/PosterRatings/Fonts/OFL.txt`. The subset script preserves its notices and renames the family to `Poster Ratings Digits`.

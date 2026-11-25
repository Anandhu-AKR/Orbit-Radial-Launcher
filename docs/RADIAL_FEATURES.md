# Orbit — Radial Features & Nested Submenu Architecture

## 1. Overview
Orbit's signature radial floating action menu (`Ctrl+Alt+Space`) provides an intuitive rotary interface anchored at the user's mouse cursor. In this release, the radial engine has been significantly expanded with:
- **Hierarchical Nested Submenus**: Multi-level radial drill-down with automatic breadcrumbs and hub back navigation.
- **Application-Specific Menus**: Automatic radial switching based on the active foreground application.
- **Dynamic Context Awareness**: Integration with Orbit's Context-Aware Action Engine for selected text, URLs, files, and folders.
- **Dynamic Sector Layouts**: Intelligent rendering supporting 4, 6, 8, 10, or 12 sectors with vector geometry calculations.

---

## 2. Nested Submenu Navigation
Sectors can link to child menus via `RadialSector.SubMenuId`.
- **Navigation Stack**: When a user selects a submenu sector, Orbit retains the parent menu in an in-memory navigation stack (`_menuHistory`).
- **Hub Back Indicator**: The center hub changes from the Orbit brand mark to a Back button (`\uE72B`) with a "BACK" pill indicator.
- **Smooth Hierarchy Traversal**:
  - Clicking the center hub pops the previous radial menu.
  - Pressing `Backspace` navigates back to the parent menu.
  - Pressing `Escape` dismisses the entire radial menu.
- **Maximum Depth**: Default recommended hierarchy is 3 levels to maintain rapid muscle memory without visual overcrowding.

---

## 3. Quick Text Integration in Radial Menus
Saved snippets and whole snippet categories can be directly bound to radial menu sectors:
- Sector type `InsertSnippet`: Instantly pastes the snippet into the target application using Windows input simulation.
- Protected Snippets: Windows DPAPI encryption is preserved at rest; raw text is never logged or exposed in menu diagnostics.

---

## 4. Bookmarks & File Favorites Sectors
- **Bookmarks**: Radial sectors bound to `OpenBookmark` launch validated HTTP/HTTPS URLs in the default or chosen browser.
- **File/Folder Favorites**: Sectors bound to `OpenFavoriteFile` verify filesystem path existence before executing, opening containing folders or terminal sessions.

# Accessibility assessment · API Emmet 0.5.0

Visual Studio Community 2026 18.13.2, experimental suffix ApiEmmet13B. Windows UI Automation queried actual dialogs by process, control type, name, value and enabled state. DTE opened commands. The operator did not press physical keys. No WCAG or screen-reader certification.

| Surface | Observed | Remaining check |
|---|---|---|
| Activation and picker | Solution path and explicit Yes/No choices, denial leaves backend off. Local file authorization displayed the selected path. Alias has a name. | Initial focus, announcement and default action using real keys |
| Catalog and inspection | Named API, method, search, schema, batch and list controls. Page ranges changed as text. Search and selection exposed details. | Long paths, long aliases, screen-reader list navigation and high contrast |
| Configure | Named profile, auth, alternative, media and stream controls. Missing OR selection produced text guidance. Project and dependency text differentiated detection, session and request choices. | Label clipping, focus order after options change and keyboard access to scrolling |
| Preview | Source selector, Generation details and Generated source readable. Multi-source Insert disabled. Vertical and horizontal scroll controls exposed. | Large text selection, zoom, visible focus and Back navigation |
| Output and packs | Named folder and starter fields. Create, conflict, cancellation and unattempted states use text. Metadata can be scrolled. | Narration of progress and errors, reading all paths without pointer input |
| Options and Tools | Registered commands invoked through DTE. Automatic setting initially false in probe. | Visual menu discovery, Options and context-menu keyboard traversal |

[HV-01](release-host-defect-register.md) fixed the shared unnamed details field. UI Automation verified the rebuilt field names. Status is marked polite. A live-region property cannot establish what any reader actually speaks. Essential messages include text independent of color. Source inspection found Close as IsCancel, no affirmative WPF button forced as default, wrapping action rows, read-only scrolling details and a scrollable configuration body. Fixed label widths and metadata heights warrant testing in narrow windows.

The [manual checklist](release-manual-signoff-checklist.md) covers physical Tab, Shift+Tab, Enter, Escape, focus visibility, screen readers, theme changes, high contrast, display and text scaling, resizing and long content. These remain open. No personal settings were changed for these checks.

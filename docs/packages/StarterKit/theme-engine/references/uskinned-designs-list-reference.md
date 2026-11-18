# uSkinned — Designs list / gallery (captured)

**Status:** Reference capture — **not** a clone spec.  
**Source:** Content › **Design** folder (list of all designs).  
**Asset:** [`uskinned-designs-list/01-designs-gallery.png`](./uskinned-designs-list/01-designs-gallery.png)

---

## 1. What the screen is

A **hub for all themes/designs** on the site — not the Theme Designer itself.

| Element | Detail |
| --- | --- |
| Tree | `Design` selected (parent of Wireframe, UMBFY, Cosmic Minimal, …) |
| Tab | **Designs** (also Content / Info on the folder) |
| Actions | **Create Design** · filter “Type to filter…” |
| List | **Card per design** (not a bare tree-only experience) |

---

## 2. Card anatomy (each theme)

| Part | Example |
| --- | --- |
| Name + edit affordance | Wireframe · UMBFY · Cosmic Minimal · UMBFY PRO |
| Status | Published |
| Updated by / Created by | User names |
| **Colour strip** | 3 swatches (brand preview) on the right edge |

---

## 3. On-page guidance (two help blocks)

**Left — “how to use” (plain language):**

- Open designer via page → Save and Preview (their flow)  
- Assign globally: Global › Content and Settings › Design style  
- Override per page: Advanced › Override design style  
- Small site thumbnail illustration  

**Right — technical (for those who care):**

- Save and publish generates CSS/JS on the server  
- Paths shown (`~/wwwroot/UMBFY/css/generated/` …)

---

## 4. Best features for UMBFY

1. **Gallery of themes with colour strips** — instantly tell designs apart.  
2. **Create Design** + filter — clear primary action.  
3. **How-to panel on the hub** — reduces “where do I assign this?” confusion.  
4. Published + ownership metadata — trust/audit without opening each node.  
5. Optional tech note collapsed or secondary (don’t lead with file paths for non-tech users).

---

## 5. UMBFY today vs this

| uSkinned | UMBFY today | Direction |
| --- | --- | --- |
| Design folder gallery cards | Designs folder in tree; themes are nodes; assign via Site › Design › Theme picker | Add a **Designs hub view**: cards with name, status, colour strip from recipe, “Set as site theme”, Open designer |
| Create Design | Create Theme under Designs | Same + start-from-preset wizard |
| How-to on hub | Docs / Editor Guide only | Inline help on Designs folder dashboard |
| Generated file paths on hub | Hashed assets under `/assets/umbfy/` | Keep for Developer mode / docs — not front-and-centre for marketers |

See plan update: Theme gallery hub in [THEME-DESIGNER-UX-PLAN.md](../THEME-DESIGNER-UX-PLAN.md).

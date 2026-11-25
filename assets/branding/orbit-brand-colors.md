# Orbit — Brand Color System

The Orbit color architecture is built for high-contrast, distraction-free desktop ergonomics, drawing direct inspiration from premium software engineering brands like Linear, Raycast, Stripe, and Vercel.

## 1. Primary Palette

| Swatch | Name | Hex | RGB | Usage |
|---|---|---|---|---|
| <span style="display:inline-block;width:16px;height:16px;background:#101114;border:1px solid #333;"></span> | **Near-Black** | `#101114` | `16, 17, 20` | Primary app canvas, deep background surfaces, app icon tile |
| <span style="display:inline-block;width:16px;height:16px;background:#1B1D22;border:1px solid #333;"></span> | **Graphite** | `#1B1D22` | `27, 29, 34` | Cards, elevated surfaces, borders, sector idle state |
| <span style="display:inline-block;width:16px;height:16px;background:#F5F6F8;border:1px solid #333;"></span> | **White (Pearl)** | `#F5F6F8` | `245, 246, 248` | Primary brand mark stroke, high-contrast headings, text primary |
| <span style="display:inline-block;width:16px;height:16px;background:#9298A3;border:1px solid #333;"></span> | **Neutral Grey** | `#9298A3` | `146, 152, 163` | Secondary typography, muted icons, shortcuts metadata |
| <span style="display:inline-block;width:16px;height:16px;background:#536DFE;border:1px solid #333;"></span> | **Electric Cobalt** | `#536DFE` | `83, 109, 254` | Focal interaction core, satellite kinetic node, primary accent |

## 2. Secondary Palette

| Swatch | Name | Hex | RGB | Usage |
|---|---|---|---|---|
| <span style="display:inline-block;width:16px;height:16px;background:#846BEB;border:1px solid #333;"></span> | **Muted Violet** | `#846BEB` | `132, 107, 235` | Workflow step badges, Quick Text categories |
| <span style="display:inline-block;width:16px;height:16px;background:#10B981;border:1px solid #333;"></span> | **Emerald** | `#10B981` | `16, 185, 129` | Status success, active profiles, running execution |
| <span style="display:inline-block;width:16px;height:16px;background:#EF4444;border:1px solid #333;"></span> | **Crimson** | `#EF4444` | `239, 68, 68` | Destructive sector actions, emergency kill switch |

## 3. Surface & Elevation Tokens (Dark Mode)

- **Canvas Background**: `#0B0C0E`
- **Surface Level 1**: `#101114`
- **Surface Level 2 (Cards)**: `#1B1D22`
- **Border Default**: `#282A30`
- **Border Focus / Active**: `#536DFE`
- **Overlay Scrim**: `rgba(11, 12, 14, 0.75)` with 20px Gaussian backdrop blur

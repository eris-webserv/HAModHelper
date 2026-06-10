# PublicServer

Restores client behavior that the dev stripped from Hybrid Animals between
version **200597** (last build with the working Public Servers button) and
**200613** (current, public-server code removed). Full reverse-engineering
notes live in the HAMP repo at `docs/protocol/VERSION_DIFF_200597_200613.md`.

## What this folder restores

**`CustomTeleporterControl.LayoutAsPublicServer`** — the teleporter miniwindow's
"Player Portals" presentation. In 200597 the window re-skinned itself whenever
`GameServerConnector.is_public_server` was set; 200613 deleted both the field
and the method, so on a HAMP server the teleporter window falls back to the
single-player layout.

- `PublicServerLayout.cs` — reproduces the method's five operations with named
  interop members (the original used raw offsets that have since shifted).
- `PublicServer.Patches.cs` — re-adds the call at the four sites that invoked
  it in 200597, gated on `NetworkManager.Instance.IsHAMPServer`.

Gating note: 200597 gated on `GameServerConnector.is_public_server`. That field
no longer exists in 200613, so we use `IsHAMPServer` (set after the server
answers MOD_HELLO) as the modern equivalent.

## Not yet restored — the rest of the `is_public_server` surface

The same field gated five other behaviors in 200597, all stripped in 200613.
They are catalogued here so they aren't rediscovered from scratch; each is a
candidate for a future patch.

| 200597 method | Public-server behavior that was removed |
|---|---|
| `CustomTeleporterControl.ShouldDisableTeleporterButton` | teleporter button is **never** disabled on a public server |
| `inventory_ctr.do_option` | non-moderators get **"Cannot place / You are not a moderator"** — a client-side build-permission gate (pairs with HAMP's moderator/admin system) |
| `FriendServerSender.PackWorldString` | packs a different world-identity byte when not on a public server (host=2 / guest=3) |
| `FriendServerInterface.CreateChatLogObj` | chat-log lines render differently on a public server |
| `inventory_ctr.crafting_inc_page` | teleporter-tab paging behaves differently |

The `do_option` moderator-placement gate is the most interesting for HAMP,
since the server already tracks admins/moderators.

## Scope deliberately left out

`OnLeftMiniwindowTabPressed` in 200597 also called
`RequestPageOfTeleportersByPageNumber(0,0)` and returned early to skip the
hardcoded-teleporter layout. We replicate only the *layout*, not that control
flow — 200613's `OnRightMiniwindowTabPressed` already requests the online list,
and duplicating it risks a double load. Whether the left tab should also show
the online Player Portals list on a HAMP server is an open design question.

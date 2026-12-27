# PublicServer

Restores client behavior that the dev stripped from Hybrid Animals between
version **200597** (last build with the working Public Servers button) and
**200613** (current, public-server code removed). Full reverse-engineering
notes live in the HAMP repo at `docs/protocol/VERSION_DIFF_200597_200613.md`.

## Full server portals

The layout activates only after a Full server answers hamp:tele 02.
Local games, Relay and older servers retain the stock layout.

- Left: Mod Portals, explicitly marked by moderators. HAMH requests
  hamp:tele 01 and displays the result with the native online slots.
- Right: Player Portals, the normal online list with search. Interacting
  with a placed portal still opens the right tab at that portal.
- Moderators get a Mod Portal toggle beside Save on Teleporter Setup.
  ShowTeleporterSetup (0xa00208) creates Teleport-save. The postfix on
  SendFinishedEditingTeleporter (0x86069c) sends the flag after C 33
  on the same DEFAULT queue. Closing without saving sends nothing.

Native v200613: CustomTeleporterControl.OnLeftMiniwindowTabPressed
(0x9fc784) normally loads hardcoded locations. The right tab (0x9fc854)
requests online pages; GameServerReceiver.OnReceive calls
DrawOnlineTeleporterSlot (0xa01808) at 0x850b5c. CraftingSlot.OnClick
(0x9e4150) only reads online destinations on the right tab. HAMH temporarily
selects that data path for clicks on the mod tab. inventory_ctr.crafting_inc_page
(0x867d44) is intercepted only for the mod tab.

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

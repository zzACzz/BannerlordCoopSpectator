# Co-op tournament network mission

The arena uses a fresh schema 2 capture from a campaign town tournament. It
preserves the native bracket and the host hero's seat. The server runs the
matches and checks the authenticated Steam identity from the capture before
accepting host controls. Guests reserve an existing seat by choosing a team
between matches. A reservation ends when the peer leaves or the match finishes.

## Campaign entry and return

Use matching client and dedicated builds with the tournament prefab and mode
strings. Enable the existing automatic campaign mission and host participation
flags (`COOPSPECTATOR_AUTOMATIC_CAMPAIGN_MISSIONS=1` and
`COOPSPECTATOR_HOST_BATTLE_PARTICIPATION=1`). Keep campaign map replication
enabled, its default setting. Start the dedicated server from the module menu
in a base-game campaign. At a town with an active fight tournament, choose the
native Join Tournament option.

The town menu builds the native opening bracket before consuming the campaign
tournament. The host saves and verifies its existing per-campaign service slot
and then joins the owned server's arena in the same process. The host starts or
watches matches. Guests choose a team to reserve a free fighter between matches.

The server publishes the final with the opening identity and match removals.
The host replays the bracket, restores the service save and matches the active
tournament by town, creation time and prize. It records the result in the
campaign's consumed-result journal and rewrites the same service slot with the
awards before acknowledging completion to the server. The campaign uses the
native prize, leaderboard, renown and influence routines. Tournament betting is
outside this flow.

Live acceptance still requires a full campaign cycle with matching builds.
Verify a host win, a host elimination and guest seat selection. On return,
verify the tournament disappears from the town, the winner's appropriate
rewards are applied once, and the server closes the arena after the service
save succeeds. A disconnect without a final should restore the checkpoint
with the tournament still available.

## Manual test entry

Use the matching client DLL, dedicated DLL, tournament menu prefab and mode
strings from this working tree.

1. Start the campaign with `COOPSPECTATOR_HOST_TOURNAMENT_CAPTURE=1` and start its
   owned dedicated server through the module menu. Enter a town fight tournament
   as a participant. Look in the campaign log for the capture message and use
   the new `tournament-opening.json` in the session directory below.

   ```text
   %TEMP%\CoopSpectator\MissionSessions\<session>\tournament-opening.json
   ```

2. Run a standalone dedicated server with the matching build and its usual
   listed server configuration. Set `COOPSPECTATOR_TOURNAMENT_SESSION` to the
   capture's `Session` value and set
   `COOPSPECTATOR_AUTOMATIC_CAMPAIGN_MISSIONS=0` for this server. Use the exact
   `ArenaScene` from the capture in the server commands.

   ```text
   add_map_to_usable_maps <ArenaScene> CoopTournament
   GameType CoopTournament
   Map <ArenaScene>
   start_game
   ```

3. Join the listed server with the matching client build. Use the same Steam
   account as the campaign capture for the host. Join with a second account to
   verify that guests can read the bracket and choose a team. Try competing for
   the same open seat. Play several matches and verify that reservations reset
   between them and qualified fighters advance.

The standalone route exercises the arena without campaign writeback. Both
routes use a multiplayer-safe fighter template with captured appearance, armor
and weapons selected from the town culture's tournament templates.

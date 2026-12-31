# Local controller and service planning on Windows

PaxCue supports a subset of the ProPresenter-style v1 HTTP commands. It can read the library and live state, control slides and assemble a service from presentations already in the library. Use the desktop editor to create or revise the slides themselves. This preview does not implement every third-party command.

Open **Automation > Companion and controllers**. This Windows controller starts **off** in a new profile. Check the port (50001 by default) and select **Turn on**. Use **127.0.0.1** on the same computer. The panel shows **On** and the local address when it is listening. The setting survives restart. Select **Turn off** after rehearsal. A port conflict leaves a saved choice inactive with **Retry** and **Turn off** available.

This protocol uses plain HTTP **without a password**. While enabled, other local programs and accounts can read private notes and stage messages, edit the service and take slides. Some GET requests change the show. Keep it off on a shared or untrusted computer. Browser-origin checks are not authentication. Do not forward the port or share it through a proxy.

This build has no LAN option for the controller. It ignores previously saved network addresses and device filters at startup. **Clear saved address** removes an inactive setting. **Turn on** explicitly replaces it with local access. The separate **Remote control** page, output routes and volunteer links have their own access rules.

## Building a rehearsal

Use a disposable show with Audience, Stage and external outputs off. The rehearsal below creates a new playlist. Replace the identifiers with UUIDs from your own local test instance. The identifiers for a library presentation and for one visit to that presentation in the service have different meanings.

| Request | Result |
| --- | --- |
| GET /version | Read the API version. |
| GET /v1/libraries | Choose a library by its UUID. |
| GET /v1/library/{library} | Read presentation names and UUIDs from items. |
| GET /v1/presentation/{presentation} | Read the groups and slide text. |
| POST /v1/playlists | Create a playlist. A 200 response includes id.uuid. |
| PUT /v1/playlist/{playlist} | Replace the entire order with an array of service items. Expect 204. |
| GET /v1/playlist/{playlist} | Read the resulting lines, visit IDs and arrangement names. |

Send JSON. A new playlist starts empty.

~~~json
{"name":"Evening rehearsal","type":"playlist"}
~~~

For the PUT, use an ordered array. In this example the presentation appears twice. Each use receives a distinct visit ID. Select a known arrangement by its exact name and read the result back. An absent or unknown arrangement can select the first one.

~~~json
[
  {"type":"header","id":{"name":"Opening"},"header_color":{"red":0.2,"green":0.4,"blue":0.6}},
  {"type":"presentation","presentation_info":{"presentation_uuid":"<library-presentation-uuid>","arrangement_name":"Full"}},
  {"type":"placeholder","id":{"name":"Local notice"}},
  {"type":"presentation","target_uuid":"<another-library-presentation-uuid>"},
  {"type":"presentation","presentation_info":{"presentation_uuid":"<library-presentation-uuid>","arrangement_name":"Full"}}
]
~~~

When reordering, read the current items and send the complete list back in the new order. Preserve each item's id.uuid. Omitting a line removes it. A retained visit ID keeps its existing presentation and arrangement. To substitute a different presentation, create a fresh line. Coordinate edits with the operator. The PUT replaces the current order, with no concurrency token. Save a copy of the workspace in PaxCue and reopen it to confirm persistence.

## Rehearsing the controls

The trigger paths below are immediate live actions. Keep them out of read polling, link previews, retries and unattended scripts. A timeout can mean a command ran but its reply was lost. Read the current cue and confirm it before another take.

| Request | Result |
| --- | --- |
| GET /v1/status/slide | Read current and next text, notes and identifiers. Treat notes as private. |
| GET /v1/presentation/slide_index | Read the current slide position. |
| GET /v1/playlist/{playlist}/1/trigger | Take the item at zero-based line 1. Headers count toward positions. |
| GET /v1/trigger/next | Take the next slide. |
| GET /v1/playlist/{playlist}/next/trigger | Take the next presentation, skipping headers and placeholders. |
| PUT /v1/stage/message | Set a private stage message using a JSON string. |
| GET /v1/stage/message | Read that message from the controller. |
| DELETE /v1/stage/message | Clear the stage message. |

A successful take returns 204. Reading the stage message does not advance a cue. Stage outputs and control connections can contain private information even when the audience text is clean. Check each route separately.

## Reproducing the local test

The controller-service mode in [the rehearsal guide](tests/Design/README.md) creates an isolated test instance on a random loopback port, with redirects and proxies disabled. It tests library reads, a new service, repeat visits, reordering, a rejected replacement, save and reopen, slide and service-item navigation, and separation of private messages from audience words. The broader screens check covers status streams and controller interactions. Neither check establishes compatibility with a particular physical console or venue network.

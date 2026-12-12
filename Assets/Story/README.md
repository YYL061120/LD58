# Story files

Each debtor has one plain-text file in this folder (`A_David.txt`, `B_Dale.txt`, ...).
The file holds the debtor's profile and every conversation the player can have with them.
`Story.txt` holds the scenes that belong to no debtor: the Monday intro, the boss's answers to a dead-end report, and the three endings.

A debtor asset (`Assets/Scripts/Gameplay/DebtorsRelatedThings/Debtors/*.asset`) only links an id (A-F),
a portrait, an optional visit background and this file. Tools > Debtline > Set Up Gameplay Scene does that linking
by file name, and Tools > Debtline > Check Story Files checks every file for mistakes.

The pixel font only has basic Latin letters. Write in English; curly quotes, long dashes and "..." are converted for you.

## Header: the profile

Everything before the first `===` line is the profile. Only `@` lines go here.

| Line | Meaning |
|---|---|
| `@name David` | Name shown everywhere. |
| `@owed 3000` | Amount owed, in dollars. |
| `@unlock A B` | The file appears only after cases A and B are closed (paid or dead end). Leave out to start visible. |
| `@phone 2137160915` | Phone number. Without one the player can't call or text. |
| `@address College Dorm` | A valid address. Without one the player can't visit. |
| `@fact Age = 20` | A confirmed profile entry. |
| `@blur Address = Rented apartment` | An unverified entry, shown grey with "(?)". Does not enable visits. |
| `@fakefact Job = Banker` | An entry proven false, shown red. |
| `@set flag` | Start with this flag already set. |
| `@proof flag` | This file is a dead end, and `flag` is the proof. Once a conversation sets that flag, the player can report the file (see below). Several flags: any one of them counts. |
| `@note text` | A note shown at the bottom of the profile. |

## Conversations

A conversation is a list of nodes. A node starts with `=== name` and runs line by line.
The player's three actions start at the nodes named `call`, `sms` and `visit`.
Leave one out and that action is not available for this debtor.

```
=== call
@cost 60
Me: Hello, Mr. David.
David: Hello? Who... who is this?
System: (His voice is shaking.)
* [Firm] You need to pay immediately. -> firm
* [Polite] There's an issue with your invoice. -> polite
```

| Line | Meaning |
|---|---|
| `David: text` | A line said by that character. The name is shown as written. |
| `Me: text` | A line said by the player. |
| `System: text` | Narration, shown without a name. A line with no `Name:` in front is narration too. |
| `* label -> node` | A choice. Consecutive `*` lines form one menu. A `[Tag]` at the start of the label is shown on the button but not said aloud. |
| `* {flag} label -> node` | A choice shown only when the flag is set. `{!flag}` shows it only when the flag is not set. |
| `-> node` | Jump to another node. `-> end` ends the conversation. |
| `? flag -> node` | Jump only if the flag is set. `? !flag -> node` jumps only if it is not set. |
| `# text` or `// text` | A comment, ignored. |

When a node runs out of lines the conversation ends.

## Commands

| Command | Meaning |
|---|---|
| `@cost 60` | Time cost of this action in minutes. Put it in the `call`/`sms`/`visit` node. Default: call 60, text 60, visit 240. |
| `@collect` / `@collect 2000` | The debtor pays (the full amount, or the given amount) and the case closes as paid. |
| `@deadend` | The case closes with nothing collected. |
| `@fact Key = value` | Add or confirm a profile entry. If it had another value, the old one is shown struck through. |
| `@blur Key = value` | Set an entry as unverified. |
| `@fakefact Key = value` | Mark an entry as false. |
| `@phone 0983...` / `@nophone` | Give the player a (new) number, or take it away. |
| `@address South District, 3rd Ave 9` / `@noaddress` | Give the player a valid address (allows visits), or take it away. |
| `@set flag` / `@unset flag` | Flags remember things between conversations with the same debtor, for example that the player was rude. |
| `@end` | End the conversation here. |

Profile changes, payments and dead ends tell the player with a short notice line, so you don't need to write one.

## Staging: what is on screen

These commands change only the picture and sound. They work in every node, including `Story.txt`,
and Tools > Debtline > Check Story Files reports a key it doesn't know.

| Command | Meaning |
|---|---|
| `@bg warehouse` | Switch the background. Keys: `dorm`, `house`, `warehouse`, `apartment`, `willow`, `willow_inside`, `store`, `exchange`, `office`, `screen`, `desk`, `black`. |
| `@show dale` / `@show dale angry` | Show a character. In a visit this is the standing figure over the scene; in a call it is the portrait in the phone frame. The second word picks a pose (`angry`, `relieved`, `shocked`, `smile`...) and falls back to the plain figure if that pose has no art. Keys: `david`, `dale`, `karl`, `jabari`, `declan`, `josiah`, `owner`, `neighbor`, `boss`, `unknown`, `none`. |
| `@hide` | Take the character away (they leave, the door shuts...). |
| `@call dialing` | Phone status in a call: `dialing`, `connected`, `hungup`, `noanswer`. A call starts dialing and switches to connected by itself at the first line someone else says. |
| `@sfx door` | Play a sound: `ring`, `pickup`, `hangup`, `unreachable`, `sms`, `door`, `knock`, `whoosh`, `snap`, `keyboard`, `success`, `fail`, `cash`, `stamp`, `tick`, `pop`, `click`, `coin`, `unlock`, `paper`, `error`, `select`. The boss's moods on a video call, recorded by the team: `grumble` (displeased), `hmm` ("hm... hm?", sizing you up), `chuckle` (pleased with himself), `sigh` (fed up), `slam` (fist on the desk), `sting` (a low, threatening swell), `tap` (fingertips on the desk). |
| `@shake` | Shake the screen once (slammed table, shouting). |
| `@wait 0.6` | Pause for that many seconds before the next line. |

Recorded sounds live in `Assets/Resources/Recorded` and win over a generated sound of the same name. Extra takes named
`grumble_2`, `grumble_3`... take turns with `grumble`, so a cue heard twice in one scene is not the same take twice.
`ArtDrafts/audio/recorded.py` (in the team's art folder) trims and levels new takes into that folder.

Without staging lines a visit shows the debtor's own location and standing figure, and a call shows the debtor's portrait,
so most files only need staging for the moments that change something:

```
=== visit
@cost 240
@sfx knock
System: You knock. Footsteps.
@show dale angry
Dale: You again.
```

## Animated words

Wrap words in a line to make them move. They work in calls, visits, texts and narration, and can sit inside a longer line.

| Tag | Looks like | Use it for |
|---|---|---|
| `<shake>..</shake>` | the letters jitter | fear, anger, panic |
| `<wave>..</wave>` | a slow wave | sing-song, dizzy, sarcastic |
| `<pop>..</pop>` | gold, each letter lands big and settles | names, money, key facts |
| `<big>..</big>` | larger, lands hard and trembles | shouting |

The typewriter slows down on `shake` and `big` words. Keep them rare: one or two per line, a few per scene.

```
Boss: <big>{target}</big>. By Friday, six o'clock.
Boss: Hit that number and there's a <pop>bonus</pop> in it for you.
```

## Placeholders in text

`{name}` the debtor's name, `{owed}` what they owe, `{total}` the week's total so far, `{target}` the week's target,
`{cut}` how much a dead-end report on this file takes off the target (half of what they owe).

## Dead ends and reports

The player can press REPORT DEAD END on any open file they have contacted at least once.

- Right: the file has `@proof` and one of its proof flags is set. The boss calls (`writeoff_ok_<id>` in `Story.txt`
  if there is one, else `writeoff_ok`), half of the debt comes off the week's target, and the file closes as WRITTEN OFF.
- Wrong: the file is not a dead end, or the proof hasn't been found yet. The boss turns it down (`writeoff_no`)
  and it costs an hour. Both cases look the same, so a report never gives the answer away.

A file that reaches `@deadend` by itself (a wasted visit, a cut line) closes with nothing off the target.
Give the player a fair way to tell a dead file from one that only looks dead:

```
@proof gone
=== sms
Woman: He closed the shop and flew home in March. One-way ticket.
@set gone
```

Tools > Debtline > Check Story Files checks that every proof flag is set by some conversation.

## Repeating an action

The player can repeat any action while a case is open, and pays the time again.
Use flags to make a second call different from the first:

```
=== call
? called -> call_again
@set called
Karl: ...
=== call_again
System: It rings out again. Nobody answers.
```

## Chinese (中文)

The game runs in English or Chinese. The ENG in the computer's taskbar switches it, and so does ENG / 中文 in the
bottom-left corner of the title screen. On first launch the game follows the browser's language.

- Every story file has a Chinese twin in `zh/` with the same name. The game always runs the English file; the Chinese
  file only supplies the words. Each line that carries text (dialogue, choices, `@note`, `@fact` / `@blur` /
  `@fakefact`, `@address`) is paired with the line in the same place in the Chinese file, node by node.
- So in the Chinese file, keep every `=== node`, every jump and every choice target exactly as in English. Keep the
  speaker word in English (`Boss:`, `Me:`), followed by an ASCII colon and a space; `zh/UI.txt` translates speaker names.
- Staging and logic commands (`@sfx`, `@show`, `@set`, `@collect`...) are read from the English file only. They can
  be added or moved there without touching the Chinese file.
- Interface text lives in `zh/UI.txt`, one `English = 中文` pair per line.
- Check Story Files reports any node whose text lines don't line up. That node then shows in English.
- Chinese is drawn in Fusion Pixel Font 12px (OFL, github.com/TakWolf/fusion-pixel-font), so it matches the pixel
  lettering. `Font_Pixel/Chinese` keeps a cut of it holding GB2312 (the 6,763 common characters) plus everything the
  game uses; a rare character outside that needs the full font from the project's releases.
- The Chinese font holds only the characters the game uses. Set Up Gameplay Scene rebuilds it from everything in
  `zh/` (Tools > Debtline > Rebuild Chinese Font does just that step).

# Story files

Each debtor has one plain-text file in this folder (`A_David.txt`, `B_Dale.txt`, ...).
The file holds the debtor's profile and every conversation the player can have with them.
`Story.txt` holds the scenes that belong to no debtor: the Monday intro and the three endings.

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

## Placeholders in text

`{name}` the debtor's name, `{owed}` what they owe, `{total}` the week's total so far, `{target}` the week's target.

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

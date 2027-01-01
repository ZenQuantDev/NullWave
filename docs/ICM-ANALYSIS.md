# ICM folders for NullWave: analysis

**State (01-Jan-2027): an idea for later. The owner chose way B, but without hurry. Nothing is moved or changed.**

**Recommendation: not the full system. Take its three good ideas (way B below).**

## What ICM is

ICM (Interpretable Context Methodology) is a way to order folders so that an AI session reads only what the task needs. Sources: [paper](https://arxiv.org/abs/2603.16021), [repository](https://github.com/RinDig/Interpretable-Context-Methodology).

| Layer | File | Question it answers | Size |
|---|---|---|---|
| 0 | `CLAUDE.md` | Where am I? | about 800 tokens |
| 1 | `CONTEXT.md` at the top | Where do I go? | about 300 |
| 2 | `CONTEXT.md` in each step folder (`01_research`, `02_script` ...) | What do I do? | 200 to 500 |
| 3 | reference files | What rules apply? | 500 to 2,000 |
| 4 | `output/` | What am I working on? | varies |

Each step folder says what it reads, what it does, what it writes and how that is checked. A person looks at the result before the next step starts. (A token is about four letters; the more a session reads, the slower and less exact it gets.)

## What NullWave has today

Measured on 01-Jan-2027, tokens counted as bytes / 4:

| What | Number |
|---|---|
| Code | about 920 C# files, 125,000 lines |
| Documents in `docs/` | 48 files |
| Links between documents | 317 |
| `CLAUDE.md` | 920 tokens: already the right size |
| Files `CLAUDE.md` tells a session to read first | **about 50,000 tokens** |
| of these `HANDOFF.md` | 6,600 tokens; changed in 68 of the last 327 commits |

Already like ICM: a short `CLAUDE.md`, one handoff file, one short record per feature (`guides/`), and `PLAN-RELEASE.md`, where every step has an expected result.

**The real problems:**
1. The start list is far too long. Most tasks need a tenth of it.
2. Open work is spread over nine documents, hand tests over three ([CODE-STRUCTURE.md](CODE-STRUCTURE.md), item 18). The same point gets updated in one and stays old in another.
3. `HANDOFF.md` is a diary and a state page in one.

The code folders are not the problem. They are ordered by topic (`Services/Library`, `Services/Audio` ...), and that fits.

## Would full ICM help?

**For it**
- A session starts with less text and finds its way faster.
- Every step has a written check.
- Only folders and text files: nothing to install, easy to undo.
- The owner can read and correct everything.

**Against it**
- **It is made for other work.** The authors describe steps that follow each other and repeat, mostly making texts, videos and courses. The paper has no part about building software and no advice for an existing project.
- **Our work jumps.** A bug goes from log to code to test and back. Numbered folders do not fit that. Only the release really is a fixed row of steps.
- **Nobody has measured the gain.** The authors say that no controlled comparison was made. Their results come from talks with a small, invited group.
- **`CONTEXT.md` is not read by itself.** Claude Code's [documentation](https://code.claude.com/docs/en/memory) does not mention it. What it does load by itself is a `CLAUDE.md` in a subfolder, as soon as a file there is read or changed.
- **Moving files is risky now.** 317 links, the tests (`DocsTruthTests`), the release and the website use fixed paths. 0.7.1 and 0.7.2 still have to go onto `main`, and every moved document is one more conflict.
- **More files can become old.** A note beside the code that nobody updates is worse than none.

**What it cannot speed up:** builds, 3,536 tests, GitHub runs and hand tests. Much of the waiting is there.

## Three ways

| | What | Gain | Cost and risk |
|---|---|---|---|
| A. Full ICM | numbered step folders, `CONTEXT.md` everywhere, documents moved | the whole method | days of moving, broken links, conflicts with two releases, fits badly |
| **B. The good parts (recommended)** | a "which task, which file" table, short notes in the folders where mistakes happen, one job per document | most of the gain | small; the larger part waits until 0.7.2 is public |
| C. Nothing | | none | every session keeps reading too much |

## Way B in steps

**Now, without moving anything (S)**
1. `CLAUDE.md`: the reading list becomes a table, and a session reads only its row. For example:

   | Task | Read |
   |---|---|
   | always | `HANDOFF.md`, "Start here" |
   | fix a bug | the note in that folder, `FEDORA-BUGS.md` if it is about Linux |
   | new feature | its row in `PLAN-0.7.3.md`, its design, its guide |
   | release | `PLAN-RELEASE.md` |
   | plugin | `PLUGINS.md` |
   | website | `DESIGN-SYSTEM.md`, `SITE-SEASONS.md` |

2. `HANDOFF.md`: "Start here" at most one page. Finished checks go below it.
3. A `CLAUDE.md` of at most 30 lines in four folders: `Services/Library`, `Services/Audio`, `plugins`, `.github`. Only rules the code does not show, for example "a partly read library must never delete anything".

**After 0.7.2 is public (M)**

4. One job per document, as in [CODE-STRUCTURE.md](CODE-STRUCTURE.md), item 18: nine lists of open work become three, three test lists become one. The ticks are the owner's, so ask before moving them.

**Not taken over:** numbered folders, `CONTEXT.md`, `output/` folders.

## How we know that it works

Do steps 1 to 3, then look at the next three tasks: how much is read before the first change, and was something important missed?
- **Good:** under 10,000 tokens (today up to 50,000) and nothing missed. Then do step 4.
- **Not good:** take the three steps back. It is one commit.

10,000 is a goal, not a measured value.

## What can go wrong with way B

| Problem | Answer |
|---|---|
| A session follows its row and misses a rule | The rules that always apply stay in `CLAUDE.md` itself |
| A folder note becomes old | At most 30 lines, only rules, no state; whoever changes the rule changes the note |
| The table names a file that is gone | One small test that every file named in `CLAUDE.md` exists |
| Two notes say different things | A rule stands in one place, the other links to it |

## Not checked

- How many tokens earlier sessions really read at the start. 50,000 is the size of the list, not a measured session.
- The open problems in the ICM repository.

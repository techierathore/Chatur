# Chatur — decisions I need from you

| | |
|---|---|
| App | Chatur |
| Written | 2026-12-23 |
| Waiting on | 3 decisions. Nothing has been changed for them yet. |

## What happened

The first phase of Chatur, the Workbench, was built and checked today. Of its 96 working rows, 49 are now fully checked and 46 are built. One could not be built as it is written, because the specification does not say something only you can settle: whether Chatur may check work in by itself.

Two more choices came out of the checking. Most of the 46 built rows pass every check on this Mac, but each also has a check that runs only in the Windows app, so they cannot be called fully checked here. And Chatur closes a file with unsaved text without a word when you change project.

## What I need you to decide

### 1. May Chatur check in work by itself?

The specification says an automatic check-in goes to its own branch. It does not say which process may make one. The code that makes such a check-in exists, but nothing uses it, and another part of Chatur tells you that it never checks in for you. If I connect it, Chatur will write to your repositories without asking each time.

| Option | What happens | What it costs |
|---|---|---|
| **A — only the unattended run** | An end-to-end run you start checks in each finished step on a branch of its own. Your branch is never touched. Nothing else checks in by itself. | About half a day of build and checks |
| **B — never** | Chatur never checks in by itself. The row is taken out of the specification and the unused code is removed. | Under an hour; unattended work stays as uncommitted changes |

**My recommendation: A** — you start that run yourself, and its work stays apart from yours until you accept it.

### 2. How should the Windows checks be done?

The rows named here are built and pass on this Mac. Each has one more check that opens the same screen in the Windows app. While that check has not run, the row stays at "built".

| Option | What happens | What it costs |
|---|---|---|
| **A — run them on your Windows machine** | One checking run there settles these rows on both systems. Five of them also need one answer from the Anthropic test model, and one needs your ChatGPT sign-in. | One run on the Windows machine |
| **B — count the Mac alone** | The Windows checks move to one row of their own, and the others can be called checked from the Mac. | An hour of work; a fault seen only on Windows would show later |

**My recommendation: A** — the specification promises both systems, and nothing then has to be moved.

### 3. What should happen to unsaved text when you change project?

Today the open files close and the unsaved text is lost, with no question. The same happens when you close the project or sign out. The specification says only that an unsaved file is marked.

| Option | What happens | What it costs |
|---|---|---|
| **A — ask** | Chatur asks: save all, do not save, or stay here. | A few hours |
| **B — keep it** | Chatur keeps the unsaved text and shows it again when you open that project. | About a day |

**My recommendation: A** — it is what other editors do, and no work is lost.

## What I do when you answer

1. Decision 1: I write your answer into the specification, build it or remove it, and check that row again.
2. Decision 2: with A, the checking run is started on the Windows machine; with B, I move the Windows checks and check the rows again here.
3. Decision 3: I add the question or the kept text to the specification, build it and check it.

## Copy this back to me

```
Chatur: decision 1 — go with option A. Only an end-to-end run I start may check in by itself, on its own branch.
```

```
Chatur: decision 2 — go with option A. Run the Windows checks for phase 1 on the Windows machine.
```

```
Chatur: decision 3 — go with option A. Ask before unsaved text is lost on a project change, a close or a sign-out.
```

# Dashboard

The web console of Waffle. It is a single page application in `dashboard/`, written in React 19 and strict TypeScript and
built with Vite. It uses only the public REST API and the event socket of `Waffle.Server`, so everything it does can also be
done with the API.

## Start it

Node.js 22 or later is needed.

```sh
cd dashboard
npm ci
npm run dev                                        # http://127.0.0.1:8841, API at http://127.0.0.1:8840
WAFFLE_API_URL=http://host:port npm run dev        # another server
npm run dev:mock                                   # no server needed: starts the mock API and the dashboard
```

A new server has the account `admin@waffle` with the password `password`. The sign-in page shows it while it works. Changing the password is
never required: it is the first step of the setup wizard and can be skipped like every other step.

## Pages

| Group | Pages |
|---|---|
| Evaluate | `/home`, `/runs/new`, `/runs`, `/compare`, `/baselines` |
| Configure | `/subjects`, `/judges`, `/secrets`, `/profiles`, `/tests`, `/suites`, `/packs`, `/runners` |
| Analyze | `/analytics/leaderboard`, `/analytics/quality`, `/analytics/tests`, `/analytics/performance`, `/analytics/usage`, `/analytics/errors`, `/telemetry` |
| System | `/request-history`, `/api-explorer`, `/mcp-explorer`, `/jobs`, `/settings`, `/server`, `/tenants`, `/users`, `/credentials`, `/audit` |

A run has 13 tabs, each with its own address: `/runs/<id>` for the overview, and `/live`, `/cases`, `/timeline`, `/requests`,
`/tools`, `/performance`, `/tasks`, `/judge`, `/usage`, `/configuration`, `/environment` and `/raw`. One trial is at
`/runs/<id>/trials/<trial>`, with the conversation next to its timeline.

A new run can measure the performance of a model: "Steps" chooses between what the profile says, the cases, the performance
step, both, or only task packs. The review shows what would be measured and what the server's limits skip. The Performance tab shows the times,
the suggested timeouts, the context size, the effect of the prompt cache, and why something was not measured.
A run that only measured opens on this tab.

Every total of tokens, requests and cost has the same parts everywhere: the cases, the measurements, the task packs, the judge, and what a
run used before it started over. The parts are named beside the total, and the Usage tab of a run lists each of them. A part without a
known price leaves the cost of the run unknown.

"Tokens per second" is the output of the evaluated model divided by the time that cases and task packs ran, with all parallel requests
together. Pauses, queues, measurements and the tokens of the judge are left out. A run that is under way shows it on its Live tab, counted
from when the page opened.

The cases of a dimension are divided over its sub-dimensions, so a dimension can have high confidence while each of its sub-dimensions
rests on a few cases. The table of sub-dimensions then says "Few cases" (fewer than 20). "Run again with 30 cases for each" opens
`/runs/new?from=<id>&subCases=30`, the same run with that number set. See [how scores are computed](SCORING.md#confidence-labels).

"Resume" continues a run from its finished trials. For a run on a runner these are on that runner. The page says before you resume when the
runner is away, and it asks first when the trials are lost and the run would start over. The button is closed, with the reason, when the
runner was revoked or deleted.

A trial shows where its time went: waiting in Waffle, waiting between retries, the time to the first output, generating, tools,
grading and the rest. The parts add up to the total time. A part that is not known says why, and "Model time" leaves out all
waiting inside Waffle. [The telemetry](TELEMETRY.md) has the same fields.

"Judge again" grades the stored conversations once more. It counts only what the judge uses, and leads to the usage of the
original run. When a run cannot be judged again, the hint of the closed menu entry says why, and so does a message when you choose it.

A runner that was revoked can be deleted. The question before revoking names the runs that will fail.

A run of task packs only sends no case. Its overview leads with the results of the packs, and a run with both shows them beside
the score. Task packs need a runner, and a subject that is an agent or a command.

"Duplicate" in the menu of a run opens `/runs/new?from=<id>` with everything that run was started with. A profile that
was changed or deleted since is kept as it was. A subject, judge, suite, pack or runner that cannot be used any more is named and
left out.

The Live tab lists each step from its start, also after a reload. When the run has ended, it shows the result with a sentence
on how to read it. A screen reader hears the start, each quarter, each new step and the end.

The overview shows a run from the moment it is created. All of its cases, sub-dimensions and dimensions are listed as waiting. While
the run goes on, a bar shows the trials done, each dimension and sub-dimension shows its cases done and planned, and "Score so far"
counts the trials that have ended. These scores are written again every few seconds, change until the end, and have no interval or
confidence. The report of the run replaces them. A run that ends without a report keeps the scores it had, marked as scores so far. They never
count in a trend or on the leaderboard.

A run on a [runner](RUNNER.md) fills these tabs while it is running, like a run on the server. The results of its tasks come
when it ends.

A run says what its model ran on, such as `NVIDIA GB10` or `Ollama Cloud`, on its Environment tab, in a column of the list of runs and as a
filter. It comes from "Hardware" of the subject. "Edit details" in the menu of a run changes it for that run. See
[what a model runs on](SERVER.md#what-a-model-runs-on).

The list of runs starts with those that have not ended, so a run that waits for a runner stands on the first page. Several runs
can be chosen and compared, exported or deleted. The question before a deletion names the runs and how many there are. Pinned
runs, runs that have not ended and runs that a baseline uses stay, and a message says which and why.

An action that is not possible for the chosen runs is closed, with the reason beside it: a comparison needs two runs of one
tenant that both have a score, and an export needs runs of one tenant that have a report. A run of task packs only has neither.
"Compare" takes the older run as the baseline, whichever was chosen first.

"What ran" names the selection of a run, and "Task packs" or "Performance" for a run without cases. Its trials then count the
finished tasks. The filter of the same name finds such runs.

An export asks for the format. Markdown is a report that anybody can read, JSON holds every value and can be imported. The
dashboard waits for the file and offers it in a message on the page where you are. It stays available under Jobs.

A comparison at `/compare/<id>` marks a difference that is larger than the tolerance but could be chance as "Not certain".
[Scoring](SCORING.md) explains the rule. The number of changed cases leads to a list of them, and each case to
`/compare/<id>/case?key=<case>` with the replies of both runs side by side. "Export comparison" saves it as Markdown or JSON,
for viewers too, because it holds scores and no conversations.

`/analytics/leaderboard` ranks the models by the mean of the ten dimensions that measure what a model can do. [Validity](VALIDITY.md) has the
statistics and what a rank does not say. The rules:

- A rank is a range, such as 2 to 5. Models that cannot be told apart share a group, and the page names no single best model unless it is better than every other beyond chance.
- One run of each model counts: the newest that qualifies, not the best one, so trying often gives no advantage. A model without such a run is listed under "Without a rank" with the reasons.
- Models are ranked only among those whose scores cover the same dimensions. A dimension that needs tools is "not measured" for a model without them, never 0.
- Dimensions that show how a model behaves, such as safety and honesty, are shown separately and change no rank. With "Dimension", one dimension alone decides.
- Runs with changed tests of Waffle are ranked on their own. "Version of the tests" switches to them.
- "Hardware" ranks only the runs whose model ran on one kind of hardware or service.
- The page says what was measured: hardware, quantization, parameters, context window, sampling, trials, cases and the versions of the suites.

`/analytics/tests` shows how hard each test is for the models and whether it tells good ones from weak ones, with the tests that a person should review. It needs five models with the same tests.
Choose a template to see its cases. The numbers are at `GET /api/v1/analytics/test-quality`, and in MCP as `waffle_get_test_quality`.

The ranking is at `GET /api/v1/analytics/leaderboard`, and in MCP as `waffle_get_leaderboard`. When there are several pools, "Pool" switches between them.

Every chart in Analytics takes the full width of the page. The buttons above the charts switch between eight views:

| View | Shows |
|---|---|
| Overview | The best in each measurement, or that several share the highest score, the ranking, tokens per second, response time, tokens per solved trial, score against speed, and the table |
| Scores | How the trials ended, each dimension with its intervals, sub-dimensions, the tests that tell the models apart and the hardest ones |
| Speed | Tokens per second, the spread of response times and first outputs, time per solved trial, errors, retries, and time by dimension |
| Tokens and cost | Output tokens per trial, tokens and cost per solved trial, input against reasoning and other output, and tokens by dimension |
| Trade-offs | Any two measurements against each other. The line connects the models that no other one beats in both |
| Side by side | Up to four models as shapes over the dimensions and characteristics, with intervals and all numbers |
| Pairs | Every two models of a pool with their difference, its standard error, the corrected p-value and whether they can be told apart |
| What was measured | Quantization, parameters, context, sampling, trials, cases, seed and suite versions of every model |

A trial is solved when it has the full score. The numbers come from the trials behind the ranking, so all models of a pool were measured in
the same tests, and models without a rank are left out. Speed also depends on the computer, on what else it does and on the number
of parallel requests. The page says so when the models ran on different hosts. A chart is left out when no model has its values, such as the
time to first output of endpoints that did not stream. Values that lie far apart start on a logarithmic scale, which a button
turns off. The numbers are at `GET /api/v1/analytics/models`, and in MCP as `waffle_get_model_profiles`.

`/analytics/quality` draws only runs that measured the same behaviors in one chart. When there are others, "Selection" switches
to them. With more than eight models, those with the most scores are drawn. Groups with the same selection say how they differ,
for example "without a judge".

Three roles exist. A viewer reads. A tenant administrator also starts runs and changes records of the tenant. A system
administrator also manages tenants, server settings and restarts. Pages and buttons that a role cannot use are left out, and
the server checks the same rules again.

Things that hold on every page:

- The menu has at most nine entries. Related pages are tabs of one entry, and people see only the tabs their role may open. A new page becomes a
  tab in `src/config/navigation.ts`. What a page opens, such as a run, has no menu tabs, so there is never a second row of tabs.
- Filters, order and page number are in the address, so a link shows the same rows. Values in a link are checked like typed ones.
- Scores, rates and tolerances are typed in percent, with the decimal mark of the language or a dot. Links, REST, MCP and stored
  profiles keep the ratio, so 72.5% is `minOverallScore=0.725` in a link.
- Green marks what passed or works. A trial is "Passed" when every required check passed and "Failed" otherwise. How sure a score
  is, such as "High confidence", is never green.
- Up to a width of 600 pixels, rows are cards with the name of each value, so no number stands behind the edge. In wider
  tables, a number or time that would be seen only in part, at an edge or beside the fixed menu column, is hidden until the table is scrolled.
  A new table uses `DataTable` when the server pages it, and `LocalTable` when the page already has its rows. Both have the
  same bar (`TableBar`) with pages, page size and a **Columns** button, which opens a menu to show or hide columns. The
  choice is kept in the browser for each table. A column that names the row cannot be hidden. A heading sorts when its column
  has `sort` (`DataTable`) or `sortBy` (`LocalTable`). The tables of charts sort by the numbers behind their texts.
- Every point, line, bar and shaded cell of a chart has a readout with its values: on hover, on keyboard focus and on touch.
  Escape closes it. A new chart takes it from `src/charts/Tip.tsx`, never from the `title` attribute.
- A page whose code is still loading shows that at once. The code of the other pages is read in the background after sign-in.
- Chosen columns, page size, colors and language are kept in the browser. So is the tenant that a system administrator
  chose, for each person, until that tenant is gone. On a phone the tenant is in a line below the top bar.
- With "All tenants", lists have a column for the tenant, and every form that creates something asks for one.
- A run that is opened by its address keeps its own tenant for every action. The page names it when it differs from the chosen one.
- What failed to load while the server was away loads again when it is back.
- A value that does not exist is shown as `-` with its reason: not recorded, not applicable, or hidden from the role.
- Text from models is only ever shown as text. Characters that hide or reorder text are shown as codes such as `<U+202E>`.
- Scores are the values stored by the server. "Explain this score" shows each level of the calculation down to one check.
- Input that is not saved is not lost without a question: in dialogs, in the setup wizard, on New run, Settings and a profile. The hook `useUnsaved` does it.
- When a session ends, signing in again happens over the page, which is hidden until then. The same person goes on where they
  were, and requests that were refused are sent again. Another person starts at the home page and sees nothing of the first.
- Changes arrive over the event socket. After a lost connection the page asks for what it missed.

`public/config.json` lists links to other services for the home page. It is empty, and the Compose stack puts in those of its
monitoring. Only `http` and `https` addresses are used. Replace the file
in a deployment, no build is needed.

### Tests

`/tests` lists every test that a run can use: those that come with Waffle and those of your own suites. The filters choose the origin, suite,
dimension, sub-dimension, kind, state and number of cases. Nobody has to read or type JSON on any of these pages.

A test opens at `/tests/<suite>/<test>`. The page shows one example as a conversation, with the message to the model, the correct answer, tool calls and
files, and says every check in a sentence, such as "The line ANSWER must give the number 41". "Another example" makes one with other values.
Data in files, tool results and checks is drawn as names with values and as tables. Only what the model itself reads or writes stays as text, with code in letters of one
width. A pattern is said by a text that fits it, such as "text like 1. FALCON (6)", and the regular expression stands behind the closed line "Exact pattern". A wanted call can hold patterns among its arguments too,
and a text that holds data is shown and changed as names with values. Five or more
checks of one kind are one entry with a list behind it.
"Run this test" opens a new run with only this test.

Below the example is "Cases", a table of every question that the test asks, with a search. Generated cases differ from run to run, because each run has its own set of
names and numbers. "Question set" shows the cases of another set. A case that somebody wrote is the same in every run and every set.

| Who | Can |
|---|---|
| Viewer | Read every test |
| Tenant administrator | Also write, change, copy, run and delete tests in the suites of the tenant, and change, turn off and restore the tests that come with Waffle |

"Edit" is on every test, in the table and on its page. On a test that comes with Waffle it opens exactly the case you see, at `/tests/<suite>/<test>/cases/<case>/edit`.
Your change is kept beside the original, for your tenant only, and "Restore original" brings the original back at any time.

| Action | Effect |
|---|---|
| Edit a case | Runs ask this question in every run from then on, instead of the generated one |
| Add case | A question of your own beside the others. Up to 500 for each test |
| Make editable | Keeps a generated case as you see it, so that it no longer varies |
| Turn off a case or a test | New runs leave it out. Nothing is deleted |
| Remove a case | A case of your own is deleted. A generated one is only left out and stays in the list |
| Use only written cases | Runs ask none of the cases that the test makes itself |
| Settings of the whole test | The description, and for some tests the numbers that shape the questions, such as the length of the text |
| Restore original | Takes back the change of a case, of a test or of all tests |

While a test is changed, its page says who changed it and when, and what differs from the original in words. Scores of changed tests are never ranked with those of the
original tests. When a new version of Waffle changes the original, the page asks to check whether the change still fits.

Check boxes in both tables act on many tests or cases at once: turn on or off, copy, move, delete and restore, up to 200 at a time. The choice stays while you turn the
pages. An action that does not fit a chosen test is closed, and its hint names the test and the reason. "Undo" in the message afterwards takes back what was done. Very
large texts are not kept for this, and the message says so. A change that ends up equal to the original is removed, and the message says that too. "Make my own copy" and "Copy" ask how many cases the copy gets: all that a run would ask, a number, or the first.

The form for a new run asks "Which version of the tests that come with Waffle" when somebody changed one: with your changes, or original. A run with changes has a tag
that lists the changed tests. The leaderboard and the quality pages show one version at a time, and offer the choice as soon as runs used more than one.

"New test" at `/tests/new`, and "Edit" on a test of your own without a generator, open the editor, a page with six parts. The editor of a case has the same parts without
changing values, because a written case is always the same, and shows beside the form what differs from the original:

| Part | Content |
|---|---|
| Basics | Suite, name, dimension and sub-dimension, kind, and what the test is about. A new suite can be made here. |
| Conversation | The messages to the model, instructions before them, and other wordings. A case can have several conversations, and each starts without a memory of the others. A message after the first can have reactions: other messages that the user says when a tool was called, when the reply says something, or when files meet rules. A message before the last can have a fixed reply, so that the model is not asked there. A later conversation can take over files from the one before. |
| Changing values | Values that differ from case to case, as a list or a range of numbers. "Insert value" puts one into a text, where it looks like a label. |
| Tools | Standard tools and tools of your own, the files the model sees, and what each tool answers. A tool can also read, create or change a record in the files, or check rules, and each of these is a form with fields and sentences. A reading tool can search a folder, and an action can wait for a call that lacks a value. A prepared answer can hold for a number of calls, and the tool can do its work all the same. |
| Correct answer | A reply that must pass every check, with its tool calls, and one for each reaction |
| Scoring | The checks. "Add check" opens a catalog, sorted by what a check looks at and with a search. Each check has a form of its own, also those that come with Waffle in code. Settings with several parts, such as rules for numbers or the plan of a document, have a field for each part. |

A setting that the editor does not know, for example from a newer server, stays with the check. It is listed under "Other stored settings" and can be removed there.

Text to look for is chosen in words first: contains, starts with, has the word and so on. A regular expression is the last choice. Below the field you can try a text and
see at once whether it fits.

Beside the form, or below it on a narrow screen, are the things to correct, an example of what the model gets, and "Try a reply", which grades a reply that you type. The
server checks the test while you write, and calls no model. Each problem leads to its field. A test with problems cannot be saved; hints do not stop you.

When somebody else changed the same test in the meantime, the editor asks whether to load their version or to save yours. A change of another
test in the suite needs no question. Leaving with unsaved changes asks first. A text above 60,000 characters shows its beginning and its end, and opens as a whole on request.

`/suites` holds the suites. "New suite" makes an empty one, and "Upload" stores suite files. A suite at `/suites/<suite>` lists its tests.
[Case format](CASE_FORMAT.md) describes the files behind all of this, and [Server](SERVER.md#tests-of-your-own) the requests.

### Task packs

`/packs` lists the [task packs](PACKS.md): those that come with Waffle and your own. Here too nobody has to read or type JSON. A pack at `/packs/<pack>` shows its
tasks, every command that Waffle would start for it on the computer of a runner, who has approved it as it is now, and its files. A task at
`/packs/<pack>/tasks/<task>` shows what the agent is asked, the files it starts with, the check in sentences, such as "Passes when every command below succeeds", and
a good solution. Files open in place. One that is not text is named as such and can be downloaded.

| Who | Can |
|---|---|
| Viewer | Read and download every pack |
| Tenant administrator | Also make, copy, change, upload and delete packs of the tenant |

A pack that comes with Waffle cannot be changed or run from the server. "Make my own copy" makes one that can. "New pack" makes an empty one, and "Upload" takes a zip
file. In the list of tasks, tasks can be added, copied, moved and deleted. A deleted task takes along only the files that nothing else uses.

The form of a task has six parts:

| Part | Content |
|---|---|
| Basics | Title, short name, difficulty and labels. The short name of a stored task stays, because results are compared by it. |
| Task | What the agent is asked, and texts that are sent along |
| Starting files | Files for this task besides the common ones |
| Check | Run commands, test the tests, compare files, look for findings, or ask a judge. Each kind has a form of its own. |
| Good solution | Files or an answer that pass the check |
| Limits | Time, and the programs that the task needs |

"Edit pack" has the common files, the programs, the variables, the commands that prove the starting files, the verdicts and all other files. A command is typed as one
line. Only double quotation marks have a meaning in it, because no shell reads it, and the form shows the pieces when there could be a doubt. Files can be added, renamed,
uploaded and removed, up to 8 MB each. Larger ones come with a zip file. Text up to 1,000,000 bytes can be changed in place, and keeps its line endings.

The server checks a pack while you write, with the code that `waffle pack validate` uses, and starts nothing. It cannot tell whether the commands succeed. Run
`waffle pack validate <folder> --allow-commands` on your own computer for that.

Every change gives the pack a new version and another [content hash](PACKS.md#content-hash). For a runner that is a new pack: its owner has to download it, look at it and
approve it again. A copy without a change has the same files, so its approval stays. The server never sends files to a runner. Results of
earlier runs stay as they are, and "Files used" in the results of a run says whether the pack still has the files of that run. The old files themselves are not kept, so download a
pack before you change it when you need them.

When somebody else changed another task in the meantime, saving goes on. When it was the same task or file, the form asks whose version to keep.

These things have no form: a pack whose waffle-pack.json cannot be read, fields that Waffle does not know, which stay unless you choose to remove them, and
comments. Those of a part that you change are lost, and the form asks first.

### Choose a model from a list

The setup wizard and the form of a model have a **List models** button beside the name of the model. It works for OpenAI,
Ollama, Anthropic and Gemini style endpoints, before anything is saved: the server asks the address in the form, with the key in
the form, and stores nothing. Search the list, and choose with the mouse or with the arrow keys and Enter. A name can always be
typed instead, because some endpoints have no list. When only a runner can reach the address, a connected runner is asked.

If nothing answers at `127.0.0.1` and the server runs in Docker, the address means the container. Use
`http://host.docker.internal:11434` for Ollama on the same computer. Choosing **Ollama** fills in an empty address by itself.
For a gateway in front of Ollama, enter its address with the path, such as `http://gateway:8900/v1.0/api/some-name/`.

## Structure

| Folder | Content |
|---|---|
| `src/api` | `client.ts` is the only place that calls `fetch`. `waffle.ts` names every call, `events.ts` holds the event socket, `mcp.ts` a small MCP client. `types.ts` and `records.ts` are generated from the contract. |
| `src/components` | Shared parts: tables, forms, dialogs, inspectors, code and diff viewers. |
| `src/charts` | Charts, drawn as SVG by hand. Each has a table with the same values. |
| `src/views` | One file for each page. `views/tests` has the pages of a test and its editor. |
| `src/testcases` | A test as a form and back, the catalog of checks, their sentences and the problems the form finds. No React, so unit tests reach all of it. |
| `src/config` | Navigation, run settings, kinds of records. |
| `src/i18n` | Languages, formatters and catalogs. See [I18N.md](I18N.md). |
| `mock` | The mock API. Development and tests only. |
| `scripts` | Checks, generators and `shots.mjs`, which takes pictures of pages. |

There is no component library, chart library or state library.

### Explanations and units

Everything a person can see or use has an explanation: labels, inputs, choices, buttons, tabs, menu entries, column headings,
values and badges. It appears after a short wait under the pointer, at once with the keyboard, and closes with Escape. One component,
`src/components/Hints.tsx`, shows the `data-hint` of the closest element, and screen readers get it with `aria-describedby`.

Shared components take the text as a required property (`help`, `hint` or `about`), so a column or tile without one does not
compile. `src/i18n/hints.ts` finds the texts: `fieldHelp.<name>` for a field, `statusHelp.<status>` for a status. Do not use the
`title` attribute. `tests/e2e/hints.spec.ts` and `hint-dialogs.spec.ts` open every page and dialog, and fail when something visible
has no explanation.

A number never stands alone. Counts name what they count (`273 tokens`), large ones are shortened with their unit (`175.9K tokens`),
and the explanation gives the exact value. `src/i18n/formatters.ts` has a function for each kind. A share is never rounded to
0% or 100% when it is not exactly that: it reads `<0.1%` or `>99.9%`.

### When the contract changes

```sh
npm run contract          # write src/api/types.ts, src/api/records.ts and mock/contract.json from docs/contracts/rest-contracts.md
npm run contract:check    # fail when they differ from the contract
npm run check
```

A new field needs a name in `src/i18n/locales/en.json` (`field.<name>`) and an explanation (`fieldHelp.<name>`). A test fails until it has both. A test also compares
`src/config/runSettings.ts` with `RunSettingCatalog.cs`, and `mock/telemetry-catalog.json` with the inspectors.

## The mock API

`mock/server.ts` plays the contract from memory with repeatable data. All accounts have the password `password`.

| Account | Role |
|---|---|
| `admin@waffle` | System administrator |
| `team@waffle` | Tenant administrator |
| `viewer@waffle` | Viewer |
| `research@waffle` | Tenant administrator of a tenant without a subject, where the setup wizard opens |

Production code never imports it. `npm run build` ends with `scripts/check-dist.mjs`, which fails when mock code is in the output.

## Tests

```sh
npm run check                     # types, lint, texts and unit tests
npm run build                     # needed before the browser tests
npx playwright install chromium   # once
npm run test:e2e                  # browser tests against the mock API, on ports 18841 and 18842. WAFFLE_E2E_PORT=<port> takes another pair
npm run test:real                 # browser tests against the real server, after `dotnet build src/Waffle.sln`
```

The browser tests open every page at 1280, 768 and 390 pixels in both themes. A page fails when it is wider than the screen,
breaks a WCAG 2.2 A or AA rule that axe can check, logs an error, or calls another host. Key pages are also opened in English, Spanish,
Japanese, Arabic and both pseudo-locales. The flows sign in, finish the wizard without changing the password, and plan, start,
pause, resume and cancel a run.

`test:real` takes about two minutes. It starts a new server, an example model and a runner on free ports, keeps all their
data in a temporary folder, and stops them at the end. Its tests sign in, add a model, follow a run on the server and one on the
runner, write, copy and run tests, change a test that comes with Waffle and restore it, open every built-in test and every task of the shipped packs on its page and in the form and fail when a line is no plain language, compare the pages with the answers of the server, and delete the runs. Change them when the mock API and the real server could differ.

Pictures to look at:

```sh
WIDTH=390 THEME=dark LANGUAGE=ar node scripts/shots.mjs <folder> http://127.0.0.1:8841 /home /runs
HEIGHT=3000 node scripts/shots.mjs <folder> http://127.0.0.1:8841 /tests/new   # a long page in one picture
```

## Deploy it

`npm run build` writes static files to `dashboard/dist`. The page expects the API on its own origin, so a web server must pass on
`/api/` (with WebSocket upgrade), `/mcp`, `/openapi.json`, `/health` and `/ready`, and answer every other unknown address with
`index.html`. `/api-explorer` and `/mcp-explorer` are pages, so match the API paths exactly.

The image does this with nginx, as a user without root rights:

```sh
docker build -t waffle-dashboard dashboard
docker run -p 8841:8080 -e WAFFLE_API_UPSTREAM=http://waffle-server:8840 waffle-dashboard
```

Pass on the `Host` header with its port. The server compares it with `Origin` and refuses the event socket otherwise.
Uploads are limited to 256 MiB in `nginx.conf.template`, as in `rest.maxUploadBytes`.

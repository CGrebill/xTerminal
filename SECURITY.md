# Security policy

## Reporting a vulnerability

Please **don't** open a public issue. Report it privately through GitHub's
**Security → Report a vulnerability** form on this repository. Include what you found, how to
reproduce it and what it affects.

You'll get an acknowledgement as soon as the maintainer can, and a fix or plan once the report is
understood. Credit is given in the release notes unless you'd rather stay anonymous.

## Supported versions

xTerminal is pre-1.0. Only the latest release gets security fixes.

## Scope

Of particular interest: anything that lets the AI assistant, an extension or the control API do
what only the user should (approve, trust, change permissions or the Vocabulary), secrets reaching
history, logs or AI context, and the elevated helper accepting operations outside its catalogue.

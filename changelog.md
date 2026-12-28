# Inky-Calendar server changelog

Releases are versioned and this changelog is updated automatically from [Conventional Commits](https://www.conventionalcommits.org/), see [Releasing](https://github.com/Atrejoe/Inky-Calendar-Server/blob/develop/RELEASING.md).

## [1.1.0](https://github.com/Atrejoe/Inky-Calendar-Server/compare/v1.0.1...v1.1.0) (2026-12-28)


### Features

* **chart:** nightly SQL Server backups, and cap SQL Server's memory ([#491](https://github.com/Atrejoe/Inky-Calendar-Server/issues/491)) ([679c757](https://github.com/Atrejoe/Inky-Calendar-Server/commit/679c7572b67742c166fcb0ab1c205293ab5a89a4))
* deploy with a Helm chart, with an optional SQL Server ([#474](https://github.com/Atrejoe/Inky-Calendar-Server/issues/474)) ([efb40e4](https://github.com/Atrejoe/Inky-Calendar-Server/commit/efb40e48938da271a6c78ed0f32f5f1b2eb00e4e))


### Bug fixes

* address SonarCloud findings in new code on develop ([#484](https://github.com/Atrejoe/Inky-Calendar-Server/issues/484)) ([3a1263d](https://github.com/Atrejoe/Inky-Calendar-Server/commit/3a1263d94752ca647b4c0e6101e3e6a698e9d9e2))

## [1.0.1](https://github.com/Atrejoe/Inky-Calendar-Server/compare/v1.0.0...v1.0.1) (2026-12-04)


### Bug fixes

* **ai:** use gpt-image-2 for AI calendar images, make the model configurable ([ea8301c](https://github.com/Atrejoe/Inky-Calendar-Server/commit/ea8301c03aeadda8fd466bd9d6ecb1dd54550ea7))

## 1.0.0 (2026-12-04)


### Features

* upgrade to .NET 11 ([#476](https://github.com/Atrejoe/Inky-Calendar-Server/issues/476)) ([a4f4925](https://github.com/Atrejoe/Inky-Calendar-Server/commit/a4f492521293b79cb86179ea202ae7ffbc97a6c8))

## [Unversioned] Releases before semantic versioning

### Features (December 2023)
- New panel: AI-powered illustration of your calender. Original idea from : [Kuvastin: Unhinged AI e-ink display](https://turunen.dev/2023/11/20/Kuvastin-Unhinged-AI-eink-display/), hinted by [Aaltuj](https://github.com/Aaltuj). 🧠
- InkyCal server is now installable as PWA (progressive web-app)
- The application is now [health-monitorable](/health) 🌡️
- Loading indicator is now used on all panels 🔃
- Some caching improvements (to be made configurable, external and scalable) 

### Fix (April 2022)
- Fixed issue where authenticated users could not create new panels ([81036bc7](https://github.com/Atrejoe/Inky-Calendar-Server/commit/81036bc70b57529fe7a187cf4a5ac9760fc20bb3))

### Features (December 2021)

- True Google calendar integration🎉 Adding Google calenders is now a matter of a few clicks.
- New York Times front-page panel, a real looker!
- Added some activity logging for panels (Date of creatiom, last modification, last access and the number of times displayed) ([e883c2f9](https://github.com/Atrejoe/Inky-Calendar-Server/commit/e883c2f9de7019ac1490251cedf70be1e9e70bc0))

### Features and fixes (November 2020)

#### Features
- Included [Changelog](/changelog) in the server UI.
- Implemented starring of panels ⭐. Starred panels are listed first too. ([16cda669](https://github.com/Atrejoe/Inky-Calendar-Server/commit/16cda669a918f1f96e8d9264a00cb638b8abb7fa))

#### UI
- Some text is more humanly pluralized ([3ae45516](https://github.com/Atrejoe/Inky-Calendar-Server/commit/3ae45516ebbf07199ba9b42e82fa6de37addac99))
- Added simpler way of removing a panel. Instead of dragging,you can just click the trash can ♻ . ([3ae45516](https://github.com/Atrejoe/Inky-Calendar-Server/commit/3ae45516ebbf07199ba9b42e82fa6de37addac99))
- Switched font in calendar panel. This font can show more accented characters and does not cause issues for unknown characters. Still does not support languages like 中文, عربى or اللغة العبرية. 
- Added explanation of relative panels heights. Allows more granular panel height configuration.

#### Bugfixes
- Prevented errors in some calendar events with special characters.
- Recurring events are now properly calculated and displayed. Performance has been improved too.

### Code quality release (September 2020)

#### Features

- Added internal error reporting
- Improvements to the calendar:
  - Better sorting
  - Improved display
  - Showed unique events only
  - Calendar deletion
  - Corrected time zones for UTC

### Winter is coming (May 2020)

#### Features

- Added a basic weather panel

### Initial Release (March 2020)

#### Features

- A UI for configuring panels for authenticated users

### Initial Release (Feb 2020)

#### Features

First working setup.

Available panels:

- A weather panel - Shows the weather for a location
- A calendar (agenda) panel - Shows a unified agenda for multiple calendars


> This changelog was created using [CS.Changelog](https://github.com/cswebworks/CS.Changelog)

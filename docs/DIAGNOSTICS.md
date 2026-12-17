# Application diagnostics

## Log location

The WPF application writes its diagnostic log to:

`%LOCALAPPDATA%\TheEndOfWandering\Logs\app.log`

Rotated files use numeric suffixes (`app.log.1`, `app.log.2`, and so on). The default policy keeps the active log plus three rotated files, with a 1 MiB rotation threshold per file.

The log directory is independent from the application data directory and SQLite database path. Passing `--data-directory <path>` changes the data root and default database location; passing `--database <path>` changes only the database file and takes precedence when both options are supplied. Neither option redirects diagnostics.

## Application data location

By default, writable application data is stored under:

`%LOCALAPPDATA%\\TheEndOfWandering`

The default SQLite file is `wandering.db` inside that directory. The executable directory is used only for application resources such as the bundled OCR language data; it is not used as the default writable data location.

Startup options:

- `--data-directory <path>` or `--data-directory=<path>`: use the specified data directory.
- `--database <path>` or `--database=<path>`: use the specified SQLite file while leaving the data directory unchanged.
- When both are supplied, the explicit `--database` file path wins.
- Relative paths are resolved against the current working directory.
- Missing, empty, or duplicate options are rejected during startup.

Changing these options does not move, copy, or delete existing databases. To relocate existing data, first create and verify a backup, then choose a destination deliberately.

## Recorded events

- Application startup and normal shutdown
- Startup initialization failures
- Unhandled WPF dispatcher exceptions
- Unhandled process exceptions
- Unobserved task exceptions

Entries include a UTC timestamp, severity, message, and exception details when available.

## Privacy and limitations

- Screenshots and OCR image buffers are never written by this logger.
- Game process memory, credentials, cookies, and authentication tokens are not collected.
- Exception messages and stack traces can contain local file paths or other diagnostic context. Review a log before sharing it publicly.
- Logging is best-effort. An inaccessible log directory must not prevent the app from starting or handling an error.
- This is diagnostic logging, not an audit trail or a replacement for database backups.


## Log export

The Settings page can create a ZIP containing only `app.log` and numbered rolling siblings (`app.log.1` through `app.log.10`) that currently exist. Other files in the log directory are not included. Export does not delete or alter the source logs and does not transmit data.

Logs can contain exception details and local file paths. The app displays a warning before export; review the ZIP before sharing it. The export intentionally excludes screenshots, OCR image buffers, game data, databases, credentials, cookies, and tokens.

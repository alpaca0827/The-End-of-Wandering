# Application diagnostics

## Log location

The WPF application writes its diagnostic log to:

`%LOCALAPPDATA%\TheEndOfWandering\Logs\app.log`

Rotated files use numeric suffixes (`app.log.1`, `app.log.2`, and so on). The default policy keeps the active log plus three rotated files, with a 1 MiB rotation threshold per file.

The log directory is independent from the SQLite database path. Passing `--database <path>` changes only the database location; it does not redirect diagnostics.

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

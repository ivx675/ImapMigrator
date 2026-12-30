# ImapMigrator

Simple IMAP-to-IMAP mailbox migration utility.

ImapMigrator copies messages directly between IMAP servers using raw message data while preserving folder structure, message flags, and internal dates.


## Features

- IMAP to IMAP migration
- Preserves folder structure
- Preserves message flags
- Preserves internal dates
- Copies raw message data
- No MIME reconstruction
- Supports TLS and STARTTLS connections
- Include specific folders
- Exclude specific folders
- Continues migration when individual messages fail
- Failed messages are saved as `.eml` files for later inspection
- Produces migration statistics
- Lightweight console application
- No external dependencies required

## Requirements

- .NET 10 Runtime or newer
- Access to source IMAP server
- Access to destination IMAP server

## Usage

```text
ImapMigrator [options]
```

### Required arguments

```text
--src-host HOST
--src-port PORT
--src-user USER
--src-pass PASSWORD
--src-security None|Tls|StartTls

--dst-host HOST
--dst-port PORT
--dst-user USER
--dst-pass PASSWORD
--dst-security None|Tls|StartTls
```

### Optional arguments

#### Copy only specific folders

```text
--src-folder FOLDER
```

May be specified multiple times.

Example:

```text
--src-folder INBOX
--src-folder Sent
--src-folder "Deleted Items"
```

#### Exclude specific folders

```text
--exclude-folder FOLDER
```

May be specified multiple times.

Example:

```text
--exclude-folder Junk
--exclude-folder Trash
```

## Examples

### Copy entire mailbox

```text
ImapMigrator ^
  --src-host mail.oldserver.com ^
  --src-port 993 ^
  --src-user user@oldserver.com ^
  --src-pass password ^
  --src-security Tls ^
  --dst-host mail.newserver.com ^
  --dst-port 993 ^
  --dst-user user@newserver.com ^
  --dst-pass password ^
  --dst-security Tls
```

### Copy only selected folders

```text
ImapMigrator ^
  --src-host mail.oldserver.com ^
  --src-port 993 ^
  --src-user user@oldserver.com ^
  --src-pass password ^
  --src-security Tls ^
  --dst-host mail.newserver.com ^
  --dst-port 993 ^
  --dst-user user@newserver.com ^
  --dst-pass password ^
  --dst-security Tls ^
  --src-folder INBOX ^
  --src-folder Sent ^
  --src-folder "Deleted Items"
```

### Exclude Junk and Trash

```text
ImapMigrator ^
  --src-host mail.oldserver.com ^
  --src-port 993 ^
  --src-user user@oldserver.com ^
  --src-pass password ^
  --src-security Tls ^
  --dst-host mail.newserver.com ^
  --dst-port 993 ^
  --dst-user user@newserver.com ^
  --dst-pass password ^
  --dst-security Tls ^
  --exclude-folder Junk ^
  --exclude-folder Trash
```

### Use STARTTLS

```text
ImapMigrator ^
  --src-host mail.oldserver.com ^
  --src-port 143 ^
  --src-user user@oldserver.com ^
  --src-pass password ^
  --src-security StartTls ^
  --dst-host mail.newserver.com ^
  --dst-port 143 ^
  --dst-user user@newserver.com ^
  --dst-pass password ^
  --dst-security StartTls
```

## How It Works

For each selected folder:

1. Creates the destination folder if it does not exist.
2. Enumerates source messages.
3. Downloads the original raw message data.
4. Appends the raw message data to the destination folder.
5. Preserves message flags.
6. Preserves internal date.

Messages are copied as raw message data. No MIME reconstruction or message modification is performed.

## Failed Messages

If a message cannot be migrated, the migration continues.

Failed messages are saved as `.eml` files under the local `Failed` directory.

Example:

```text
Failed
└── user
    ├── Inbox
    │   └── UID_12345.eml
    ├── Sent
    │   └── UID_67890.eml
    └── Trash
        └── UID_55555.eml
```

This ensures that no message is lost and problematic messages can be reviewed or imported manually later.

## Example Output

```text
Starting migration...

Connecting to source IMAP mail.oldserver.com:993
Connecting to target IMAP mail.newserver.com:993

Copying folder Inbox (2345 messages)
Inbox: 1000/2345
Inbox: 2000/2345

Folder 'Inbox' copied 2345 messages, 0 failed, in 47.3s (49.6 msg/s)

Copying folder Sent (654 messages)

ERROR Folder='Sent' UID=123456:
Invalid Date header

Folder 'Sent' copied 653 messages, 1 failed, in 12.8s (51.0 msg/s)

Migration completed.
Copied=2998
Failed=1
Time=60.1s

Failed messages were saved to:
Failed\user\
```

## Notes

- Existing destination folders are reused.
- Missing destination folders are created automatically.
- Destination folder structure matches the source mailbox.
- Messages are copied as raw byte data.
- No MIME reconstruction is performed.
- Message content is not modified during migration.
- Folder names are preserved.
- Message flags are preserved.
- Internal dates are preserved.

## Limitations

Current version limitations:

- No resume support
- No duplicate detection
- One-way migration only
- Sequential message processing

## License

MIT License
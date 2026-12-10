# CEMS Recovery and Incident Response

## Recovery

- Retain database backups and migration history.
- Roll back application files only after confirming database compatibility.
- Never recreate or drop a production database as a routine rollback.
- Restore from the approved backup and migration state when data recovery is required.

## Incident response

- Disable the affected privileged account through Identity.
- Preserve bounded security logs without passwords, tokens, or secret values.
- Rotate compromised SQL or deployment credentials.
- Review role assignments and recent administrative mutations.

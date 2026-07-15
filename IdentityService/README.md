Identity Service
================

Hard coded accounts
-------------------

The identity service is set up with a number of hard coded accounts as an interim solution until we implement proper account management.  The password for these accounts can be configured.

To change the password for one of the hard coded accounts:

1. Update the configuration setting managing the password, e.g. Identity.PasswordAlice. This configuration setting can be found in the relevant key vault for production and staging.  For the local development environment, the password are configured in the docker-compose file.

2. Delete the relevant entries in the AspNetUsers table in the identity service database.  This table contains one row for each account.  Hard coded accounts will not be re-seeded if a corresponding account already exists in this table.

3. Restart the identity service to trigger re-seeding.  This can be done with the command `kubectl delete pod ccp-staging-identity-76bb674d56-nr9d6` (replacing the pod name with the correct name).  Make sure to restart all identity pods if multiple instances are running.

4. Verify that the pods start correctly and check the pod logs to see that the expected accounts were set up.  There are three different log messages to look for:

    * "alice created" (debug) for accounts successfully created.
    * "alice already exists" (debug) if the account already existed in the account table. In this case, the account was not updated.
    * "failed to create account for alice" (error) when we attempted but were unsuccessful in creating the account.  More details about the error is provided with this log message.

Never, ever configure these accounts with the same password in the local development environment and any of the environments that are publicly accessible, e.g., staging and production.

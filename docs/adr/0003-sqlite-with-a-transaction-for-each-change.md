# SQLite with a transaction for each change

People count thousands of photos at field stations, where the power can fail at any moment. A count
that the app marked as "Saved" must never be lost. There is no network and no server.

The app uses one SQLite database for each season, through `Microsoft.Data.Sqlite`. The database is in
the user data folder, on the internal disk of the computer.

- **Each change is one transaction.** The app shows "Saved" only after the transaction is complete.
- **The database uses the WAL journal with `synchronous=FULL`.** SQLite then waits for the disk at
  the end of each transaction, and
  [the transaction stays after a power failure](https://www.sqlite.org/pragma.html#pragma_synchronous).
  With the usual setting for WAL, `NORMAL`, a power failure can remove the last transactions.
- **One copy of the app uses the database.** It opens the database with `locking_mode=EXCLUSIVE`.
  The system removes this lock when the program ends, also after a crash. A second start shows a
  message.
- **An empty box is `NULL`**, and 0 is a number. The tables refuse other values.
- **Each change of the tables is a migration with a number.** Before a migration, the app makes a
  copy of the database. A migration that users have never changes. An app refuses a database with a
  higher number than it knows.
- **Each start makes a copy of the database**, and the app keeps the copies of the last 10 starts.
  It also keeps the first copy of each of the last 10 days with a start, so that many starts in one
  day do not remove the older copies. Before the copy, it checks the database, so that copies of a
  damaged database never replace the good ones. The copies have a number, and it gives the order of
  the starts and of the days, because the clock of a computer can be wrong after a power failure. A
  copy is one complete file without the WAL journal. If a copy is not possible, the user can count,
  and a message tells them to inform the data manager.
- **Results of other people will have their own tables.** When the app combines the files of several
  people, it can then take the results back without a change to the counts of this computer.

## Options that we did not choose

- **One file for each photo or each season, for example JSON.** The app would have to write files in
  a way that is safe after a power failure, and to search through 40,000 photos itself. SQLite does
  both, and has very good tests for a power failure.
- **`synchronous=NORMAL`.** It is faster, but a saved count could be lost. One person makes only a
  few changes in a second, so the time of the disk is not a problem.
- **A database on the disk with the photos.** The user can remove this disk during a save. It also
  frequently has a format without protection against a power failure.
- **A separate file as a lock for the second start.** It must be correct in the same cases as the
  lock of the database, and it is one more file that can stay behind.

## Results

- No other program can open the database while the app is open. Close the app to look at it.
- A disk that says "written" too early can lose data, also with these settings. Copies of the
  database limit the damage.
- The database is a part of the [public interface](0002-semantic-versions.md). The app reads each
  older database.
- The native SQLite library is in the packages. A security correction of SQLite needs a new package
  of the app.

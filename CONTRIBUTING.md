# How to contribute

Read the [code rules](docs/coding-conventions.md) and the [glossary](GLOSSARY.md) before you write
code. The [specification](docs/specs/photo-counter-v1.md) says what the app must do, and the
[decision records](docs/adr) say why it is built like this.

This code is public, but it has [no open source license](README.md#copyright).

## Checks

One command checks the format, the compiler warnings and the static analysis, runs all tests, and
makes the two packages:

```sh
python tools/check.py
```

It needs the .NET SDK of `global.json` and Python 3.12 or newer. The program `dotnet` must be on the
`PATH` or in the folder `.dotnet` of your user folder.

The checks run on the computer of the developer before each push. Turn this on one time in each
clone:

```sh
git config core.hooksPath .githooks
git config privatewords.file /path/to/your/private-words.txt
```

The hook does two things:

1. It stops the push if a new commit contains a word from your private word list, or if there is no
   list. The history of this repository is public, so the check reads each new commit, and not only
   the last state. The list has one word on each line. Keep it outside the clone.
2. It runs `tools/check_commit.py`. This checks a clean copy of the commit, so that a file that is
   not in the commit cannot hide a failure.

After the push, a maintainer shows the result on the pull request as "Local checks":

```sh
python tools/check_commit.py --report
```

GitHub Actions runs the same command for each pull request when it is available. Read the code of a
pull request from another person before you run its checks, because the checks run that code on your
computer.

## Test photos

This command draws photos of three megapixels with the time of a camera, for a test by hand:

```sh
dotnet run --project tests/NestPhotoCounter.TestPhotos -- new-folder
```

## Power failure test

A virtual computer runs the app without a screen and counts as fast as it can. The test stops it
hard at a random moment, starts it again, and compares all counts with the changes that the app
marked as "Saved". The virtual disk has a cache, and each stop loses the data in it that the app did
not flush. Run this test after a change to the way that the app saves, copies or opens the database.

You need Linux with KVM and QEMU, a raw image of an Ubuntu 24.04 system, and the kernel and the
initrd of that system. The test does not change the image. Make the test program and two more
images:

```sh
dotnet restore --locked-mode
dotnet publish tests/NestPhotoCounter.PowerFailure --no-restore --configuration Release --runtime linux-x64 --self-contained --output app
cp tests/NestPhotoCounter.PowerFailure/run.sh app
app/power-failure-guest photos app/photos
truncate --size 260M app.img && mkfs.ext4 -d app app.img
truncate --size 64M data.img && mkfs.ext4 data.img
```

Then start the test. 200 stops need approximately 15 minutes:

```sh
python tools/power_failure.py --system system.img --kernel vmlinuz --initrd initrd.img --app app.img --data data.img
```

With `--mode unsafe --stops 10`, SQLite does not wait for the disk. The test must then find lost
counts. This shows that the test can find them.

## Packages

```sh
python tools/package.py
```

The packages are in the folder `out`. The command stops if it finds no license text for a part from
other people. Two options change the packages:

- `--extra-files FOLDER` makes packages for one receiver. They also contain the files of the folder
  and the source code.
- `--public-release` stops if there are extra files, or changes that are not in a commit.

## Branches

| Branch           | Use                               | Made from | Goes into            |
| ---------------- | --------------------------------- | --------- | -------------------- |
| `main`           | Released versions only, with tags |           |                      |
| `develop`        | The newest code, default branch   | `main`    |                      |
| `feature/<name>` | One change                        | `develop` | `develop`, squash    |
| `release/X.Y.Z`  | A release                         | `develop` | `main`, merge commit |
| `hotfix/X.Y.Z`   | An urgent correction of a release | `main`    | `main`, merge commit |

Do not push to `main` or `develop`. Each change goes through a pull request.

## Commits

Commit subjects and pull request titles follow
[Conventional Commits](https://www.conventionalcommits.org): `type(scope): summary`.

- The types are `build`, `chore`, `ci`, `docs`, `feat`, `fix`, `perf`, `refactor`, `revert`, `style`
  and `test`.
- A `!` before the colon marks a [breaking change](docs/adr/0002-semantic-versions.md).
- The subject of the squash commit is the title of the pull request.

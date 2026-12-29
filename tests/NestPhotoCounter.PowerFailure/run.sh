# The first program of the virtual computer. tools/power_failure.py starts it: run.sh SEED [unsafe]
mount -t proc proc /proc
mount -t tmpfs tmpfs /tmp
mkdir -p /run/data
mount /dev/vdc /run/data || exec echo "Unhandled: the disk of the database does not open"
stty -echo -onlcr
export HOME=/tmp DOTNET_EnableDiagnostics=0
exec /run/app/power-failure-guest count /run/app/photos /run/data/app "$@"

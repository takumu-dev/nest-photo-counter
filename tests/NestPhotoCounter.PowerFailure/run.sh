# The first program of the virtual computer. tools/power_failure.py starts it: run.sh SEED [unsafe]
mount -t proc proc /proc
mount -t tmpfs tmpfs /tmp
mkdir -p /run/data
mount /dev/vdc /run/data || exec echo "Unhandled: the disk of the database does not open"
stty -echo -onlcr
# The shell wrote a control code. The first line of the program must start on a new line.
echo
export HOME=/tmp DOTNET_EnableDiagnostics=0
exec /run/app/power-failure-guest count /run/app/photos /run/data/app "$@"

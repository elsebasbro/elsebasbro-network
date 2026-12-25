#!/usr/bin/env bash
# Prueba local con Mono 6, libgdiplus y OpenSSL 3. No instala nada ni configura SMB.
set -eu
cd "$(dirname "$0")/.."
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
mkdir "$work/certs" "$work/vistas"
for k in $(seq 1 20); do
  openssl req -x509 -newkey rsa:2048 -nodes -keyout "$work/certs/$k.pem" -out "$work/certs/$k.crt" -days 2 -subj "/CN=elsebasbro.local" 2>/dev/null
  openssl pkcs12 -legacy -export -inkey "$work/certs/$k.pem" -in "$work/certs/$k.crt" -out "$work/certs/$k.pfx" -passout pass:test
done
function compilar_prueba {
 mcs -define:TESTING -langversion:5 -r:System.Drawing -r:System.Windows.Forms -r:System.Security -r:System.Runtime.Serialization -r:System.Xml -r:System.Core -platform:x64 -main:"Elsebasbro.$1" -out:"$work/$1.exe" ./*.cs "tests/$1.cs"
}
compilar_prueba Checks
mono "$work/Checks.exe" "$work/certs"
compilar_prueba UI
mono "$work/UI.exe" "$work/certs/1.pfx" "$work/vistas"
echo "Pruebas terminadas."

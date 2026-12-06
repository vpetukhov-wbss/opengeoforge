#!/bin/sh
# Internal client only: no external URL, redirect following or credentials in argv.
set -eu
method=$1
path=$2
content_type=$3
identity=$4
case "$method" in GET|POST|PUT) ;; *) exit 2 ;; esac
case "$path" in rest/*|reference/wms\?*|gwc/rest/*|gwc/service/wmts\?*|reference/gwc/service/wmts\?*|reference/gwc/rest/seed/*) ;; *) exit 2 ;; esac
case "$path" in *'..'*|*'\'*|*'#'*|*'://'*) exit 2 ;; esac
umask 077
config=$(mktemp /tmp/opengeoforge-curl.XXXXXX)
trap 'rm -f "$config"' EXIT HUP INT TERM
case "$identity" in
  admin)
    password=$(cat /run/secrets/geoserver_password)
    case "$password" in ''|*[!0-9a-f]*) exit 2 ;; esac
    test "${#password}" -eq 64
    printf 'user = "opengeoforge_admin:%s"\n' "$password" > "$config"
    ;;
  anonymous) test "$method" = GET ;;
  *) exit 2 ;;
esac
curl --config "$config" --silent --show-error --include --connect-timeout 5 --max-time 30 \
  --max-filesize 1048576 --proto '=http' --request "$method" \
  --header "Content-Type: $content_type" --data-binary @- --write-out '\n%{http_code}' \
  "http://127.0.0.1:8080/geoserver/$path"

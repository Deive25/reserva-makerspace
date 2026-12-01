#!/usr/bin/env bash
# Calcula o hash (sha256, em base64) do <script type="importmap"> do index.html publicado e o escreve no _headers
# publicado, no lugar do marcador __HASH_DO_IMPORTMAP__ (plano do 1.11, decisão 15).
#
# Por que existe: o importmap é gerado pelo dotnet publish com os nomes dos arquivos (que levam o hash do conteúdo), então
# o hash muda a cada publicação, e a CSP precisa dele para liberar esse único script em linha sem 'unsafe-inline'.
#
# Uso: scripts/hash-do-importmap.sh <pasta publicada>     (a pasta que tem o index.html e o _headers, ou seja, o wwwroot)
# Roda no ubuntu-latest e no Git Bash do Windows: só precisa do perl (módulos Digest::SHA e MIME::Base64, que vêm com ele).
set -euo pipefail

pasta="${1:?Uso: $0 <pasta publicada, com o index.html e o _headers>}"
index="$pasta/index.html"
cabecalhos="$pasta/_headers"
marcador="__HASH_DO_IMPORTMAP__"

[ -f "$index" ] || { echo "Não achei $index" >&2; exit 1; }
[ -f "$cabecalhos" ] || { echo "Não achei $cabecalhos" >&2; exit 1; }
grep -q "$marcador" "$cabecalhos" || { echo "O marcador $marcador não está em $cabecalhos" >&2; exit 1; }

# O hash vale para o texto exato entre as tags (espaços e quebras de linha inclusive), como o navegador o enxerga: o
# parser de HTML troca CRLF por LF antes de a CSP calcular o hash, então o script faz a mesma troca (o index.html publicado
# no Windows traz CRLF, e o do ubuntu, LF; o hash tem de ser o mesmo nos dois). O arquivo é lido em modo binário. Falha se houver zero ou mais de um importmap, ou se ele estiver vazio.
hash="$(perl -MDigest::SHA=sha256 -MMIME::Base64=encode_base64 -e '
    local $/;
    open(my $f, "<:raw", $ARGV[0]) or die "Não consegui ler $ARGV[0]: $!\n";
    my $html = <$f>;
    my @blocos = $html =~ m{<script\s+type="importmap"\s*>(.*?)</script>}sg;
    die "Esperava um único <script type=\"importmap\"> em $ARGV[0] e achei " . scalar(@blocos) . ".\n" if @blocos != 1;
    die "O importmap de $ARGV[0] está vazio: a publicação não o preencheu.\n" if $blocos[0] eq "";
    my $texto = $blocos[0];
    $texto =~ s/\r\n?/\n/g;
    print encode_base64(sha256($texto), "");
' "$index")"

# Troca o marcador sem tocar no resto do arquivo (-0 lê o arquivo todo; o hash vai por variável de ambiente, não pela linha de comando).
HASH="$hash" perl -0pi -e 's/__HASH_DO_IMPORTMAP__/$ENV{HASH}/g' "$cabecalhos"

echo "importmap sha256-$hash escrito em $cabecalhos"

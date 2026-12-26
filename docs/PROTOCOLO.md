# CH690 LCD: protocolo USB

Fonte: análise estática de `CH690.node` (DeepCool 1.2.18), sem executar o módulo, confirmada depois por
capturas do software oficial e por envios nossos à tela real.
SHA-256 do módulo: `78170f4f3c3d27322039edb526e082b5ea9af5bc81b87f81c00779cdb0d0bdb0`

## Regras de segurança

1. Só enviar pacotes confirmados pela análise estática **e** por uma captura do software oficial.
2. Nunca enviar comandos deduzidos, variações "para ver o que acontece" ou pacotes de outros modelos.
3. Nunca implementar atualização de firmware, bootloader ou troca da logo de inicialização.
4. Os envios permitidos são só três: imagem, brilho e `05 01`. Qualquer outro precisa aparecer em captura do software
   oficial, ser documentado aqui e ter autorização explícita do responsável pelo projeto.
5. Ao primeiro erro de comunicação, parar. Jamais correr risco de inutilizar a tela.

## Situação

A comunicação necessária para o programa está resolvida desde 23/12/2026: os três envios foram testados na tela real, sem
erros USB, e confirmados visualmente. O que resta em "Em aberto" não impede o programa e não deve ser
investigado por tentativa.

## Dispositivo

- VID `0x3633`, PID `0x0030`; o módulo compara os dois valores exatos antes de abrir.
- Driver WinUSB, transferências bulk.
- O módulo só escreve na tela (endpoints OUT). Não há leitura de resposta pelos endpoints.
- Primeiro endpoint OUT: imagem (timeout de 30 s). Segundo endpoint OUT: comandos gerais (timeout de 1 s).

## Checksum

Soma de todos os bytes, truncada em 16 bits, little-endian.

## Envio de imagem (primeiro endpoint OUT, pacotes de 512 bytes)

### 1. Início

| Offset | Tamanho | Conteúdo |
|---|---|---|
| 0 | 5 | `53 74 61 72 74` ("Start") |
| 5 | 1 | `01` |
| 6 | 4 | tamanho dos dados, u32 LE |
| 10 | 2 | checksum dos dados |
| 12 | 2 | quantidade de blocos, u16 LE (tamanho / 505, arredondado para cima) |
| 14 | 498 | zeros |

### 2. Blocos de dados

| Offset | Tamanho | Conteúdo |
|---|---|---|
| 0 | 5 | `74 72 61 6E 73` ("trans") |
| 5 | 2 | número do bloco, u16 LE, começando em 1 |
| 7 | 505 | dados; o último bloco é completado com zeros |

Se o tamanho for múltiplo exato de 505, o módulo oficial envia um bloco extra só com zeros.

### 3. Fim

`44 43 4C 64 66 69 6E 69 73 68` ("DCLdfinish") + 502 zeros.

## Comando geral (segundo endpoint OUT, 46 bytes)

| Offset | Tamanho | Conteúdo |
|---|---|---|
| 0 | 2 | `AA 2E` (`2E` = 46, tamanho total) |
| 2 | 42 | comando, completado com zeros |
| 44 | 2 | checksum dos 44 bytes anteriores |

Endpoint `0x04` (bulk OUT). Somente estes comandos foram observados:

| Comando | Quando | Significado |
|---|---|---|
| `05 01` | uma vez, ao abrir o software, antes do primeiro quadro | inicialização; efeito exato desconhecido |
| `04 00 NN` | ao mudar brilho; também reenviado com `64` ao girar e redefinir o layout | brilho, `NN` de `00` a `64` (0 a 100) |

Valores de brilho observados: `00`, `30` (48) e `64` (100). Qualquer outro comando é proibido.

## Confirmado em `01_uso_normal.pcap` (21 s, 348 quadros)

- Os 348 quadros batem com a análise estática: estrutura, checksum, contagem e numeração dos blocos, zeros finais.
- Dados da imagem: JPEG baseline 1024x600, 3 componentes, gerado pelo ffmpeg (Lavc). Cerca de 47 KB por quadro.
- Endpoint da imagem: `0x02` (bulk OUT). Cada quadro leva cerca de 6 ms; média de 16,3 quadros/s com vídeo.
- Nenhuma leitura, nenhum erro e nenhum comando geral no uso normal.
- A captura começou 20 s depois de o software abrir, portanto não mostra a inicialização.

## Confirmado em `02_sequencia.pcap` (6 min, 5084 quadros)

- 5084 quadros com estrutura e checksum corretos, sem erros USB. Em 23 deles o tamanho era múltiplo de 505 e apareceu o bloco extra de zeros previsto.
- Todos os quadros têm 1024x600. Rotação e layout vertical são desenhados no JPEG, sem comando à tela.
- Imagem parada: o software reenvia cerca de 16 quadros/s, quase todos idênticos. Intervalo mediano 62 ms; máximo 354 ms.
- Ao fechar: os quadros param, sem comando de encerramento. Observando a tela, ela mantém a imagem por cerca de 5 s, toca a logo por quase 2 s e apaga.
- Ao abrir: leitura padrão dos textos de identificação USB, `05 01` e depois os quadros. A tela acorda sem reconectar.

## Formato dos JPEGs oficiais

Os 5432 quadros completos das duas capturas têm a mesma estrutura: baseline, 1024x600, YCbCr 4:2:0, sem intervalos de
reinício, segmentos na ordem comentário, uma tabela de quantização, tabelas de Huffman, cabeçalho do quadro e dados.
Maior quadro observado: 50.872 bytes. Esse é o nosso limite, porque a capacidade real da tela é desconhecida.

## Proteção contra imagens grandes demais

O arquivo escolhido pelo usuário (foto, GIF ou vídeo de qualquer tamanho) nunca é enviado. Ele é só desenhado em um
quadro novo de 1024x600, e é esse quadro que vai para a tela. As travas, na ordem:

1. `JpegFrameEncoder` comprime o quadro e reduz a qualidade até ele caber em 50.872 bytes, o maior quadro visto no
   software oficial. Se nem a menor qualidade couber, nada é enviado.
2. `JpegFrame.Parse` confere de novo tamanho, resolução e formato, e recusa o que passar. O limite é `JpegFrame.MaxLength`.
3. `EncodedFrame` só aceita um `JpegFrame` já conferido, e só `Ch690.Protocol` consegue criar pacotes. Não existe outro
   caminho até a tela.
4. `FrameStreamer` mantém o ritmo oficial, de um quadro a cada 62 ms, seja qual for a velocidade do vídeo.

Os testes cobrem o pior caso (ruído colorido puro) e todos os temas prontos.

## Verificação da etapa 4

`Ch690.Protocol` recria, byte a byte, todos os pacotes dos quadros completos e todos os comandos das duas capturas.

## Primeiro envio real (`03_primeiro_envio.pcap`, 23/12/2026)

- Enviados uma vez: `05 01` e o quadro 3200 de `02_sequencia.pcap` (relógio em 23:18). O software da DeepCool estava
  fechado, mas os serviços dele continuavam ativos; nenhum dos executáveis analisados cita o WinUSB.
- Os 89 pacotes gravados são idênticos aos oficiais, sem erros USB. O quadro levou 6,6 ms.
- Abrir a tela pelo nosso programa, sem enviar, não gera nenhum tráfego USB.
- Resultado visual: apareceu a imagem, depois a logo, e a tela apagou. O tempo não foi medido.

## Envio contínuo por 30 s (`04_envio_continuo.pcap`, 23/12/2026)

- `05 01` e o quadro oficial 3200 repetido 483 vezes. Todos os pacotes corretos, sem erros USB.
- Intervalo entre quadros: mediana 62,4 ms, máximo 77,5 ms.
- Resultado visual: funcionou.

## Imagem própria por 30 s (`05_imagem_propria.pcap`, 23/12/2026)

- JPEG do SkiaSharp (JFIF, duas tabelas de quantização, 41.126 bytes). Os 478 quadros gravados por inteiro são idênticos
  entre si e têm estrutura e checksum corretos. Sem erros USB; intervalo máximo de 77,6 ms.
- A gravação começou tarde e não tem os 15 primeiros pacotes: `05 01` e o começo do primeiro quadro.
- Resultado visual: funcionou. A tela aceita os JPEGs do SkiaSharp.

## Programa próprio (`06_programa.pcap`, 23/12/2026)

- 440 quadros em 27 s, todos corretos e sem erros USB. Ao sair, nenhum quadro foi cortado.
- Brilho enviado pela primeira vez por nós, sempre logo após um quadro completo, como no oficial: `3C`, `1E` e `64`.
  A tela aceitou os três comandos sem erro, e o brilho mudou como esperado.
- Com a tela em uso, um segundo programa não consegue abri-la (WinUSB nega o acesso).

## Relógio e sensores (`07_sensores.pcap`, 24/12/2026)

- 345 quadros em 21 s, com imagem redesenhada a cada segundo. Todos corretos, sem erros USB; intervalo máximo de 77,9 ms.
- Vídeos e GIFs usam o mesmo envio, com a imagem mudando a cada quadro, e funcionaram na tela. O tráfego
  deles não foi gravado.

## Em aberto

- [ ] Efeito exato de `05 01`
- [ ] O que a tela faz com pacotes recebidos durante a logo. Não testar: o programa evita esse momento. Na única retomada
      gravada do software oficial, ele voltou 47,9 s depois de parar, com a tela já apagada (`02_sequencia.pcap`)
- [ ] Duração exata da logo: estimada a olho em quase 2 s e, em outra ocasião, de 3 a 4 s
- [ ] Se a tela aceita intervalos maiores que 354 ms sem quadros (o limite observado para apagar é de cerca de 5 s)
- [ ] Se o brilho é gravado na memória permanente
- [ ] Se a tela aceita quadros maiores que 50.872 bytes (só com evidência em captura oficial)

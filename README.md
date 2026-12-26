# CH690 LCD

Programa leve para a tela LCD do gabinete DeepCool CH690, feito para substituir o software oficial.

> Projeto independente, sem ligação com a DeepCool. DeepCool e CH690 são marcas dos seus donos.

![Seis dos temas que acompanham o programa](docs/imagens/temas.jpg)

## O que ele faz

- Mostra imagens, GIFs e vídeos na tela, na horizontal ou na vertical
- Relógio, data, temperatura, uso, frequência e consumo da CPU e da placa de vídeo, em texto, barra, anel ou gráfico
- Editor visual com temas prontos, stickers animados e cores que mudam conforme o valor
- Barras, ondas, círculos e montanhas que se movem com o som do computador
- Troca de layout sozinho quando um jogo ou programa abre, ou quando o Windows é bloqueado
- Mostra a música em execução (Spotify, navegadores e outros) e o volume do Windows
- Fica na bandeja e pode iniciar com o Windows

Com o mesmo vídeo e as mesmas métricas, em um Ryzen 7 5700X, o programa oficial usou de 66 a 70% de um núcleo e 370 MB
de memória; este, 20,5% e 187 MB.

## Instalação

Precisa do Windows 10 versão 2004 ou mais novo, de 64 bits, e de um gabinete CH690 com a tela USB `3633:0030`.

1. Baixe o `CH690-LCD-x.y.z.exe` da página de versões (Releases) e abra. O instalador ainda não tem assinatura digital,
   então o Windows pode mostrar um aviso.
2. Feche o software da DeepCool, também na bandeja. Os dois não usam a tela ao mesmo tempo.
3. Abra o CH690 LCD. A imagem aparece uns 15 segundos depois, tempo que garante que a logo da tela já terminou.

O instalador também adiciona:

- **um serviço do Windows que lê os sensores**, para o programa não precisar ser administrador. Ele só lê enquanto o
  programa está aberto e não aceita comandos;
- **o driver [PawnIO](https://pawnio.eu)**, de código aberto, para ler a temperatura, a frequência e o consumo da CPU.

Ao desinstalar, o PawnIO e os seus layouts permanecem. Os layouts ficam em `%LOCALAPPDATA%\Ch690Lcd`.

## Segurança da tela

O programa só envia à tela o que o software oficial foi visto enviando: a imagem, o brilho e a inicialização. Não mexe
no firmware nem na logo, respeita o tamanho e a velocidade observados no oficial e para no primeiro erro. O que se sabe
da comunicação está em [docs/PROTOCOLO.md](docs/PROTOCOLO.md).

Mesmo assim, foi testado em um único gabinete, com CPU AMD. Use por sua conta e risco. Se a sua tela não aparecer, abra
uma issue; não tente adaptar o programa a outros modelos.

## Compilar

Com o SDK do .NET 11:

```
dotnet build
dotnet run --project tests/Ch690.Tests
dotnet run -c Release --project src/Ch690.App
powershell -ExecutionPolicy Bypass -File installer/build.ps1
```

O último comando gera o instalador em `artifacts/`. Fora do instalador, as métricas aparecem como `--`, porque dependem
do serviço. Para desenvolver sem a tela, `src/Ch690.Simulator.App` mostra uma tela virtual.

## Licença

[MIT](LICENSE). Os componentes de terceiros têm licenças próprias, listadas abaixo.

## Créditos

Sensores por [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), desenho por
[SkiaSharp](https://github.com/mono/SkiaSharp) e instalador por [Inno Setup](https://jrsoftware.org/isinfo.php). As
licenças estão em [installer/licencas](installer/licencas/LEIA-ME.txt) e a origem das imagens, em
[CREDITOS.md](src/Ch690.App/themes/CREDITOS.md).

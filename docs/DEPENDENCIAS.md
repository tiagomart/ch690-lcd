# Dependências e distribuição

O objetivo é publicar o programa no GitHub e fazê-lo funcionar no computador de outras pessoas.

## O que precisa estar no computador

| Dependência | Para quê | Se faltar | Licença |
|---|---|---|---|
| Windows 10 versão 2004 ou mais novo, 64 bits | WinUSB, janelas e bandeja | não funciona | |
| .NET 11 Desktop Runtime | executar o programa | vai embutido no instalador | MIT |
| [PawnIO](https://pawnio.eu) 2.2.0 | ler temperatura, frequência e consumo da CPU | esses valores aparecem como `--` e o programa avisa | GPL-2.0 com exceção |

O driver WinUSB da tela já faz parte do Windows. O software da DeepCool não é necessário, mas também instala o PawnIO:
**testar sempre também em um computador sem ele**.

## PawnIO no nosso instalador

- Deve ser instalado junto com o programa, a partir do instalador oficial sem modificações:
  <https://github.com/namazso/PawnIO.Setup/releases> ou `winget install --id namazso.PawnIO --exact`.
- Conferir a assinatura digital ou o SHA-256 antes de executar. Versão 2.2.0, segundo o winget:
  `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`.
- Não reinstalar se já existir uma versão igual ou mais nova, e não remover ao desinstalar o nosso programa: outros
  programas podem usá-lo.
- Informar ao usuário que um driver será instalado e incluir a licença e o link do código-fonte.

## Bibliotecas incluídas

| Biblioteca | Uso | Licença |
|---|---|---|
| LibreHardwareMonitorLib 0.9.6 | sensores | MPL-2.0 |
| SkiaSharp | desenho, GIF e JPEG | MIT |

As imagens dos temas e seus créditos estão em `src/Ch690.App/themes/CREDITOS.md`. Os stickers de
`src/Ch690.App/stickers` foram desenhados para este projeto.

A música em execução vem dos controles de mídia do Windows (10 versão 2004 ou mais novo), sem internet nem conta. Só
aparecem programas que se integram a eles, como Spotify e navegadores.

O som que move os desenhos é o que o Windows está tocando, nunca o microfone. Nada é gravado: só o último instante fica na
memória, para ser desenhado. Programas que protegem o áudio contra cópia podem aparecer em silêncio.

Os vídeos usam o Media Foundation, que faz parte do Windows. As edições "N" do Windows precisam do Media Feature Pack, e
formatos como HEVC podem precisar de uma extensão da Microsoft Store.

As licenças de tudo que é distribuído, inclusive das dependências indiretas, estão em `installer/licencas` e são
instaladas com o programa. Ao trocar a versão de um pacote, atualizar também o `LEIA-ME.txt` de lá.

## Instalador

`installer/build.ps1` baixa o PawnIO e o Inno Setup, confere o SHA-256 dos dois, publica o programa e o serviço com o
.NET embutido e gera `artifacts/CH690-LCD-<versão>.exe`. A versão vem de `Directory.Build.props`.

- A pasta é fixa, em Arquivos de Programas: o serviço roda com todos os direitos do computador, então ninguém sem
  administrador pode alterar os arquivos dele.
- O serviço (`Ch690LcdSensors`) inicia com o Windows, mas só abre os sensores com o programa conectado. O canal é de
  mão única: quem conecta só lê. Se uma leitura travar por 30 s, ele se encerra e o Windows o inicia de novo.
- O instalador não tem assinatura digital, então o Windows pode avisar que não conhece o autor.

## Pendências para distribuir

- [x] Instalador, com o PawnIO e o serviço de leitura dos sensores
- [x] Iniciar com o Windows
- [ ] Testar o instalador: atualizar por cima, desinstalar e, em um computador sem o PawnIO, instalá-lo
- [ ] Testar com CPU Intel, placas NVIDIA e Intel: a seleção dos sensores foi escrita para elas, mas só testada com dados simulados
- [ ] Testar em outro gabinete CH690, para confirmar que o identificador da interface USB é o mesmo
- [ ] Nunca publicar `capturas/` nem arquivos do software da DeepCool

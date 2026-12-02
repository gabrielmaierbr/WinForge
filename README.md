# WinForge

Ferramenta para Windows que prepara uma **ISO personalizada do Windows 11** e configura o computador depois da instalação, sem depender de serviços na nuvem.

- **WinForge Studio** — monta o `autounattend.xml` (idioma, usuários, personalização, segurança, debloat, domínio) e gera uma nova ISO a partir da ISO oficial da Microsoft, levando junto os instaladores, papéis de parede e o backup de drivers que você escolher.
- **WinForge Setup Center** — vai dentro da ISO e abre no primeiro acesso ao Windows instalado: instala os runtimes, oferece restaurar os drivers, instala os programas e depois mostra um painel com rede, domínio, usuários, impressoras, energia e diagnóstico.
- **WinForge Drivers** — ferramenta avulsa para fazer backup dos drivers de um computador antes de formatar e reinstalá-los depois.

> A ISO original nunca é alterada. Tudo que muda o Windows é opcional, começa desmarcado e pede confirmação.

## Download

Baixe o `.zip` da versão mais recente em **[Releases](https://github.com/gabrielmaierbr/WinForge/releases)**, extraia numa pasta e abra o `WinForge Studio.exe`.

```
WinForge Studio.exe
Ferramentas\
  WinForge SetupCenter.exe   (vai dentro da ISO)
  WinForge Drivers.exe       (backup e instalação de drivers)
  oscdimg.exe                (gera a ISO)
```

O Studio verifica novas versões ao abrir (botão ao lado do título). Com um clique ele baixa o zip do Release, confere o SHA-256 publicado pelo GitHub, troca os arquivos e reabre já atualizado; se a pasta não permitir gravação, abre a página de download.

## Como funciona

1. **ISO de origem** — escolha a ISO oficial do Windows; edições, idiomas e arquitetura são detectados.
2. **Windows e idioma** — idioma, teclado, região, nome do computador, fuso e, se quiser, ingresso no domínio durante a instalação.
3. **Usuários** — conta Microsoft, conta local ou usuários definidos agora.
4. **Personalização** — Explorador, barra de tarefas, teclado e papéis de parede (área de trabalho e tela de bloqueio).
5. **Segurança e sistema** — opções que alteram proteção (sempre desmarcadas, com aviso) e plano de energia.
6. **Debloat** — remoção seletiva de aplicativos do Windows; nada vem marcado.
7. **Aplicativos** — biblioteca de programas (baixados agora pelo instalador oficial, com hash conferido) e instaladores da sua pasta.
8. **Drivers** — backup dos drivers deste computador e, se quiser, leva o backup na ISO.
9. **Revisar e gerar ISO** — confira o resumo e gere a nova ISO.

Depois da instalação, o Setup Center segue esta ordem: runtimes → oferta de restaurar drivers → programas da biblioteca → instaladores da sua pasta. Em seguida, o painel permite configurar DNS e IP fixo, ingressar no domínio, trocar o nome do computador, criar usuários, adicionar impressoras e unidades de rede, ajustar energia, Área de Trabalho Remota, proxy, consultar o Windows Update, exportar um relatório e salvar um perfil de configuração para repetir em outros computadores.

## Segurança e privacidade

- Nenhuma telemetria. A única consulta automática é a da versão mais recente nos Releases do GitHub.
- Senhas nunca são salvas no projeto nem em logs. Quando o Windows exige que uma senha vá na ISO (usuários predefinidos ou ingresso no domínio), o Studio avisa.
- Processos externos são chamados com argumentos separados (sem montar linha de comando em shell).
- Drivers: só backup e restauração de pacotes que você exportou; nada é baixado da internet. Pacote alterado é recusado.

## Requisitos

- Windows 10/11 x64 para usar o Studio; a ISO alvo é o Windows 11 x64.
- Espaço livre de cerca de duas vezes o tamanho da ISO para gerar a nova imagem.
- Para compilar: [SDK do .NET 10](https://dotnet.microsoft.com/download).

## Compilar

```powershell
dotnet build WinForge.slnx
dotnet test WinForge.slnx
.\build.bat
```

O `build.bat` compila, roda os testes e gera os executáveis em `dist\` e o zip de Release em `release\`. Os executáveis aceitam `--demo` (Setup Center e Drivers) para ver as telas sem instalar nada.

## Estrutura

| Projeto | Função |
|---|---|
| `WinForge.Core` | Modelos, catálogos e validação (sem dependência de Windows) |
| `WinForge.Unattend` | Geração do `autounattend.xml` e dos scripts |
| `WinForge.Application` | Fila de instalação, relatórios, drivers, perfis, atualizações |
| `WinForge.Windows` | Integração com o Windows (APIs, PowerShell, winget, pnputil) |
| `WinForge.Deployment` | Leitura e geração da ISO |
| `WinForge.Studio` | Aplicativo principal (WPF UI) |
| `WinForge.SetupCenter` | Instalação e painel pós-instalação (WPF UI) |
| `WinForge.Drivers` | Ferramenta avulsa de drivers (WPF UI) |

## Licença

Copyright (C) 2026 gabrielmaierbr

O WinForge é software livre sob a **[GNU General Public License v3.0](LICENSE)**: você pode usar, estudar, modificar e redistribuir, inclusive em empresas, desde que versões modificadas distribuídas também sejam GPL v3 com o código-fonte disponível. Não é permitido transformá-lo em software de código fechado.

O `Ferramentas\oscdimg.exe` incluído no zip é da Microsoft (Windows ADK) e não faz parte desta licença.

## Estado

Em desenvolvimento ativo. Recursos que alteram o Windows (rede, domínio, usuários, impressoras, drivers) foram conferidos em modo demonstração e estão em teste em instalações reais.

# Abrir o Xadrez RPG na Unity

No Unity Hub, adicione a pasta `Game` do clone. Ela contém `Assets`, `Packages` e `ProjectSettings`. A versão registrada em `ProjectSettings/ProjectVersion.txt` é **6000.6.10f1**, com URP 2D.

Abra `Assets/_Game/Scenes/Board.unity`, aguarde a importação e pressione **Play**. Essa cena abre o menu dos três modos e é a única na lista de build. A cena de exemplo da Unity fica disponível como modelo no Editor.

## Ajustes e verificação

- Em `Assets/_Game/Resources/RpgBalance.asset`, confira renda, saldo máximo, atributos, custos e habilidades.
- Em `Assets/_Game/Resources/HallSettings.asset`, confira o terraço, enquadramento, luzes, áudio e cartas.
- Em **Window → General → Test Runner**, execute EditMode e PlayMode. Siga o [roteiro de partida](RPG-Prototipo.md) para conferir seleção, animações e áudio.

Versione os arquivos de `Game/Assets` com os respectivos `.meta`. A pasta [Art](../../Art/) reúne as fontes editáveis externas. Os passos históricos da instalação estão em [Setup](Setup.md).

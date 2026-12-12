# Áudio original — primeira versão

Os arquivos foram compostos/sintetizados localmente por `Tools/generate_game_audio.py`, sem samples, gravações ou músicas baixadas. Os timbres de cordas e flauta são aproximações sintéticas; esta versão ainda precisa de avaliação auditiva do autor dentro do jogo. A tentativa de geração externa não chegou a iniciar por falha de autenticação.

Arquivos em `Game/Assets/_Game/Audio`:

- `Music/Salao_Alegre_Loop.wav`: música do **menu**, aprovada pelo autor e preservada. Instrumental em Sol maior, 88 BPM, 32 compassos, aproximadamente 87,27 segundos. Cordas dedilhadas, melodia de flauta sintética e acompanhamento de baixo suave. Caudas circulares para repetição, sem voz.
- `Music/Partida_Aventura_Loop.wav`: música da **partida**, 112 BPM, 32 compassos, aproximadamente 68,57 segundos. Mais movimento melódico, cordas em ritmo marcado, baixo pulsante e percussão sintética de tambor de mão, aro e chocalho. Harmonia entre Mi menor e Sol maior, mantendo um clima de aventura. Sem introdução ou encerramento em silêncio; notas, percussão e reflexões atravessam a emenda de forma circular.
- `SFX/Peca_Movimento_01.wav` a `03`: três variações curtas de contato de madeira, para a aterrissagem da peça.
- `SFX/Ataque_Impacto_01.wav` a `03`: três variações de impacto com breve deslocamento de ar. O impacto começa cerca de 55 ms depois do início do arquivo.

Formato: WAV PCM 16 bits, 44.100 Hz; música estéreo e efeitos mono. As duas faixas e as seis variantes estão associadas em HallSettings.asset. Consulte RPG-Prototipo.md para os campos opcionais e o roteiro de teste.

## Conferir na Unity

1. Espere a Unity importar os arquivos na pasta `_Game/Audio`.
2. Selecione cada WAV e ouça pelo preview do Inspector.
3. Para **as duas músicas**, use um AudioSource 2D (`Spatial Blend = 0`) com `Loop` ativado. Comece com volume de 0,2 a 0,3. Os WAVs contêm ciclos completos: não espere um silêncio de encerramento para reiniciar. Na integração, troque a faixa ao entrar/sair da partida.
4. Para os efeitos, use reprodução pontual (`PlayOneShot`), sem loop. Alterne as três variações para reduzir repetição.
5. Dispare movimento na aterrissagem. Para sincronizar o impacto do ataque exatamente ao dano, considere os 55 ms de preparação do arquivo.

Sugestão de importação: música em Streaming/Vorbis com qualidade alta; efeitos em Decompress On Load/PCM. Preserve os WAVs originais. Não há necessidade de normalizar os efeitos: os picos já têm margem antes de saturar.

O manifesto `audio_manifest.json` registra duração, canais e pico dos arquivos. Para regenerar, execute o script com Python e NumPy a partir da raiz do repositório.

Use `--gameplay-only` para gerar somente a faixa da partida, preservando os arquivos já aprovados. As verificações dos WAVs incluem formato, ausência de saturação e continuidade da amplitude na emenda. A audição dentro da Unity ainda precisa ser realizada. As prévias em `Art/Previas/Audio` têm fade de saída apenas para apresentação; use os arquivos completos da pasta `Music` para repetir.

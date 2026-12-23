# 3-bit ADPCM against a real console

1. Get the audio of the real console, [prkvfJd8mSI](https://www.youtube.com/watch?v=prkvfJd8mSI), and of the emulator, [H84KChJR19s](https://www.youtube.com/watch?v=H84KChJR19s), with yt-dlp.
   Then `ffmpeg -i video.webm -ac 1 -ar 48000 out.wav`. We cut the long one in pieces: `coherence.py` needs its first 320 seconds.
2. `align.py` finds the sounds of the emulator inside the recording. `fine.py` gives the exact speed of one of them.
3. `coherence.py emulator.wav console.wav` compares 3 sounds: how alike, gain at each frequency, and the speed of the chip. `results.txt` is its output.
   In the third piece, the total "corr" is not useful, because it goes past the part that could be followed. The table under it only uses the good parts.
4. `track.py` follows the speed along the recording. `find3bit.py` looks for the table of the chip in dumps.

## With the sounds of the NJ033 cartridge

`python -I game_samples.py dump.nes folder` decodes the 45 sounds and saves their codes in `folder/samples.npz`. Then `python -I decoder_test.py folder/samples.npz 0 1` changes the rules one by one and
counts how many sounds still end at exactly 0. To go faster, run 4 at the same time: `0 4`, `1 4`, `2 4` and `3 4`. Output: `results NJ033.txt`.

# Linux and Mac

I don't have either of them, so GitHub's computers do it: `.github/workflows/linux-and-mac.yml` builds the app on Windows, Linux and Mac, exports 20 seconds of each demo and of a song with all the chips, and compares the sound of the three.

It runs with every release, or by hand: Actions > Linux and Mac > Run workflow.

It says if the app starts, opens songs and sounds the same. It doesn't open the window, so clicks, drawing and live sound still need a person.

## Result

1.7.1, 29 December 2026, on `ubuntu-latest` and `macos-latest`: the 5 songs are the same as on Windows, 0 samples different. [The run](https://github.com/Minitube-5601Xd/FamicloneStudio/actions/runs/52417127985).

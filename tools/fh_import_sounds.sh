#!/usr/bin/env bash
# Cuts the downloaded horror sounds into Fear and Hunger cues (ogg, mono).
#   bash tools/fh_import_sounds.sh <folder with the 7 mp3s>
# Cue = first two parts of the file name (fh_scream_2.ogg -> fh_scream); each cue picks a take at random.
set -e
IN="$1"
OUT="$(cd "$(dirname "$0")/.." && pwd)/FearAndHunger/assets/sounds"
mkdir -p "$OUT"
cd "$IN"
SCREAM=jusatti890-scream-horror-sfx-490909.mp3
HIT=universfield-horror-impact-hit-567238.mp3
GHOST=dragon-studio-ghost-horror-sound-382709.mp3
S3=freesound_community-horror-sfx-3-103708.mp3
S2=freesound_community-horror-sfx-02-37508.mp3
FLESH=tanweraman-flesh-growing-horror-392360.mp3
LURK=alesiadavina-horror-sound-lurking-horror-monster-189948.mp3

cut() { # src start end out [extra filters]
  local f="afade=t=in:d=0.03,afade=t=out:st=$(python -c "print(max(0,$3-$2-0.35))"):d=0.35"
  [ -n "$5" ] && f="$5,$f"
  ffmpeg -hide_banner -loglevel error -y -ss "$2" -to "$3" -i "$1" -ac 1 -ar 44100 -af "$f" -c:a libvorbis -q:a 4 "$OUT/$4.ogg"
}
low() { echo "asetrate=44100*$1,aresample=44100"; }   # pitch+speed down (bigger, slower)

# screams (three real takes + one pitched down into something not human)
cut $SCREAM 0.40 3.90 fh_scream_1
cut $SCREAM 4.00 8.90 fh_scream_2
cut $SCREAM 9.10 14.0 fh_scream_3
cut $SCREAM 4.00 8.00 fh_scream_4 "$(low 0.78)"
# a hit landing
cut $HIT 0 3.1 fh_hit_1
cut $HIT 0 2.6 fh_hit_2 "$(low 0.85)"
# rising out of the ground
cut $FLESH 0 3.18 fh_rise_1
cut $FLESH 0 3.18 fh_rise_2 "$(low 0.8)"
# the growl while it hunts
cut $LURK 0.3 6.2 fh_growl_1
cut $LURK 0.3 5.0 fh_growl_2 "$(low 0.82)"
cut $LURK 2.6 6.2 fh_growl_3 "$(low 1.12)"
# a ghostly voice (with chat lines)
cut $GHOST 0.4 1.75 fh_ghost_1
cut $GHOST 0.4 1.75 fh_ghost_2 "$(low 0.75),aecho=0.8:0.7:120|260:0.4|0.25"
cut $GHOST 0.4 1.75 fh_ghost_3 "areverse,aecho=0.8:0.7:90:0.4"
# stingers when one shows up
cut $S3 0.5 4.99 fh_sting_1
cut $S2 0 3.4 fh_sting_2
cut $S2 0 3.4 fh_sting_3 "$(low 0.8)"

# the dread loop: everything slowed, muffled and smeared into a ~40s bed
ffmpeg -hide_banner -loglevel error -y \
  -i $LURK -i $FLESH -i $S2 -i $GHOST -i $S3 \
  -filter_complex "\
[0]atrim=0.3:13.8,$(low 0.6),lowpass=f=900,aecho=0.8:0.8:400|900:0.5|0.35,volume=1.4[a];\
[1]$(low 0.5),lowpass=f=700,aecho=0.8:0.85:500:0.5,adelay=9000,volume=0.8[b];\
[2]atrim=0:3.4,$(low 0.55),lowpass=f=1200,aecho=0.8:0.8:300|700:0.4|0.3,adelay=19000,volume=0.7[c];\
[3]atrim=0.4:1.75,$(low 0.6),aecho=0.8:0.9:500|1100:0.5|0.4,adelay=27000,volume=0.6[d];\
[4]atrim=0.5:4.99,$(low 0.5),lowpass=f=600,aecho=0.8:0.8:600:0.5,adelay=31000,volume=0.6[e];\
[a][b][c][d][e]amix=inputs=5:normalize=0,atrim=0:42,afade=t=in:d=2,afade=t=out:st=39:d=3,alimiter=limit=0.7" \
  -ac 1 -ar 44100 -c:a libvorbis -q:a 3 "$OUT/fh_dread_1.ogg"
echo "done -> $OUT"

# second batch (optional: only if these two are in the folder too)
SCREAM2=jusatti890-scream-horror-sfx-490893.mp3
ROAR=alesiadavina-horror-sound-monster-roar-2-189933.mp3
if [ -f "$SCREAM2" ]; then
  cut $SCREAM2 0.2 3.4 fh_scream_5
  cut $SCREAM2 0.2 3.2 fh_scream_6 "$(low 0.85)"
fi
if [ -f "$ROAR" ]; then
  cut $ROAR 0.1 3.0 fh_roar_1
  cut $ROAR 0.1 3.0 fh_roar_2 "$(low 0.8)"
  cut $ROAR 0.1 2.2 fh_roar_3 "$(low 1.12)"
fi
echo "batch 2 done"

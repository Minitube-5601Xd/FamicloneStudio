; FamicloneStudio : the ROM of the DPCM polyphony.
;
; The CPU mixes 1 to 6 wave voices and a sample, and the DPCM channel plays the result. There is no sound chip.
; There is a ROM for each number of voices, NUM_VOICES : see make_poly.bat.
;
; How it works :
;  - The DPCM channel plays a loop of 4081 bytes that never ends, in the 8KB of RAM of the cartridge (MMC5, mapped
;    at $C000). The CPU writes new bytes ahead of it. There are no interrupts and no gaps between samples.
;  - The CPU and the DPCM channel share the same clock, so the position of the channel is always known : each frame
;    takes a fixed number of bytes, on average (68.9 in NTSC, 83.1 in PAL, 82.1 in a Dendy). It can't drift, as long as
;    the picture is never turned off (the length of the NTSC frames depends on it).
;  - The mixer knows the level of the DAC, because it is the one who moves it. Every byte takes it as close as it can
;    to the mix, so the errors never add up.
;  - The songs are lists of changes for each frame, one for the registers of the 2A03 and another one for the mixer. The
;    mixer runs a few frames ahead, that is what the CPU has to spare when a frame has a lot of work.
;  - The gamepad is only read when the DPCM channel is not going to read memory : in the NTSC CPU that ruins both the
;    buttons and, with some addresses, the byte of the sample.
;
; PolyDpcmRomFile.cs writes the tables, the songs, the waves and the samples.

.if NUM_VOICES > 3
PAIRS       = 1             ; Two voices in each meter, there can only be 8 sprites in a line.
VOICE_COLS  = (NUM_VOICES + 1) / 2
WAVE_BANK   = 1             ; Their waves don't fit in the RAM of the console, they go to a second bank of the one of the cartridge.
.else
PAIRS       = 0
VOICE_COLS  = NUM_VOICES
WAVE_BANK   = 0
.endif
NUM_METERS  = 4 + NUM_VOICES + 1
NUM_COLS    = 4 + VOICE_COLS + 1

; Commands of the mixer, PolyDpcmRomFile.cs has the same ones.
CMD_VOLUME  = $20           ; + voice * 16 + volume. Before it : step, wave and phase of each voice, sample, stop, bank and jump.

AHEAD       = 8             ; Frames that the mixer goes ahead.
RING        = $c000         ; What the DPCM channel plays...
RING_LEN    = 4081
LEVELS      = $d000         ; ...and the level of the DAC after each byte.
LEAD_IN     = 3             ; Bytes. The registers of the 2A03 are written after the picture, 4 bytes later than the start of the frame.

INFO_BANK   = $80
SCREEN_BANK = $81           ; Code and tables of the picture, also at $A000.
info_nam    = $a000         ; The screen, 1KB.
info_songs  = $a400         ; Number of songs - 1.
info_smp    = $a500         ; 128 samples of 8 bytes : bank, address (2), length (2), loop.
info_list   = $b000         ; 48 songs of 64 bytes : name (28), mixer bank, address (2), registers bank, address (2).
SONG_MIX    = 28
SONG_REG    = 31

SCOPE_UP    = 80            ; Tiles, see make_poly_gfx.py.
SCOPE_DOWN  = 161
NUM_THEMES  = 4

MMC5_PRG_MODE  = $5100
MMC5_CHR_MODE  = $5101
MMC5_PROTECT1  = $5102
MMC5_PROTECT2  = $5103
MMC5_EXRAM     = $5104
MMC5_NAMETABLE = $5105
MMC5_RAM_6000  = $5113
MMC5_PRG_8000  = $5114      ; Lists of changes.
MMC5_PRG_A000  = $5115      ; Samples, waves, information.
MMC5_PRG_C000  = $5116      ; RAM.
MMC5_PRG_E000  = $5117

.segment "ZEROPAGE"
; Mixer.
ph_lo:      .res NUM_VOICES ; Phase of each voice.
ph_hi:      .res NUM_VOICES
sum:        .res 1
level:      .res 1          ; Of the DAC.
idx:        .res 1
left:       .res 1          ; Bytes to do in this frame,
count:      .res 1          ; and in this turn.
out:        .res 2          ; Next byte of the ring,
out_left:   .res 2          ; and how many until its end.
smp:        .res 2          ; Next value of the sample,
smp_left:   .res 2          ; how many until the end of the bank,
smp_rest:   .res 2          ; and how many after that.
smp_on:     .res 1
smp_bank:   .res 1
smp_first:  .res 6          ; Copy of the entry of the table.
; Lists.
mix_ptr:    .res 2
mix_bank:   .res 1
mix_wait:   .res 1
reg_ptr:    .res 2
reg_bank:   .res 1
reg_wait:   .res 1
reg_lock:   .res 1
; Time.
gen:        .res 1          ; Frames mixed,
play:       .res 1          ; and frames played.
gen_acc:    .res 2          ; Half CPU cycles since the DPCM channel took a byte.
play_acc:   .res 2
play_pos:   .res 2          ; Position in the ring.
region:     .res 1          ; 0 NTSC, 1 PAL, 2 Dendy.
bytes_min:  .res 1          ; Bytes per frame, one less than the longest ones,
acc_add:    .res 2          ; half cycles that are left,
acc_byte:   .res 2          ; and half cycles that a byte takes.
nmi_mode:   .res 1          ; 0 count only, 1 play.
nmi_flag:   .res 1
; Screen.
upload:     .res 1          ; 0 nothing, 1 and 3 the halves of the oscilloscope, 2 name of the song and colors, 4 the name again.
upload_adr: .res 2
shown:      .res 1          ; There are 2 screens : the oscilloscope is drawn on the other one, so that both halves are always of the same wave.
save_sp:    .res 1
half:       .res 1
theme:      .res 1
last_play:  .res 1
; Gamepad.
pad_new:    .res 1
pad:        .res 1
pad_prev:   .res 1
pad_got:    .res 1

song:       .res 1
num_songs:  .res 1          ; Minus 1.
tmp:        .res 2
tmp2:       .res 2
tmp_y:      .res 1
regs:       .res 24         ; Copy of the registers, for the meters.

.segment "OAM"
oam:        .res 256

.if ::WAVE_BANK
.segment "CARTWAVES"
.else
.segment "WAVES"
.endif
waves:      .res NUM_VOICES * 256 ; One page per voice, with every value 4 times.

.segment "RAM"
heights:    .res 64         ; Oscilloscope.
meter_ring: .res 128        ; Volume of the voices and the sample, for 16 frames of 8 bytes.
meters:     .res NUM_METERS
name_buf:   .res 28

; $0100 to $017F is the picture that is on its way to the PPU, the stack only needs the rest.
picture     = $0100

.segment "HEADER"
    .byte "NES", $1a
    .byte 1                 ; Written by the app.
    .byte 1
    .byte $50, $08          ; MMC5, NES 2.0.
.if ::WAVE_BANK
    .byte 0, 0, $09, 0      ; 32KB of RAM. It uses 16.
.else
    .byte 0, 0, $07, 0      ; 8KB of RAM.
.endif
    .byte 0, 0, 0, 0        ; Byte 12, PAL : written by the app.

.segment "INFO"
    .incbin .sprintf("rom_poly%d.nam", NUM_VOICES)

.segment "CHR"
    .incbin "rom_poly.chr"

.segment "TABLES"
bits_table:     .res 256, $55   ; Byte that moves the DAC,
move_table:     .res 256        ; and how much, for each distance to the mix.
volume_table:   .res 512        ; 16 volumes x 32 values.
silence:        .res 256, 16    ; Of the sample.

; ----------------------------------------------------------------------------------------------------------------------
; The mixer : about 42 cycles per byte and 36 more for each voice. It runs in RAM and the values that change are inside the code.
; ----------------------------------------------------------------------------------------------------------------------

.segment "RAMCODE"

mix_loop:
.repeat ::NUM_VOICES, v
    clc
    lda ph_lo+v
.ident(.sprintf("step_lo%d", v)):
    adc #0
    sta ph_lo+v
    lda ph_hi+v
.ident(.sprintf("step_hi%d", v)):
    adc #0
    sta ph_hi+v
    tax
    ldy waves+v*256, x
.ident(.sprintf("volume%d", v)):
    lda volume_table, y
.if v > 0 .or ::NUM_VOICES = 1
    clc
.endif
.if v > 0
    adc sum
.endif
.if v < ::NUM_VOICES - 1
    sta sum
.endif
.endrepeat
    ldy idx
smp_read:
    adc silence, y
    sec
    sbc level
    tax
    lda level
    clc
    adc move_table, x
    sta level
level_write:
    sta LEVELS, y
    lda bits_table, x
ring_write:
    sta RING, y
    inc idx
.if ::NUM_VOICES > 4
    beq :+                  ; Too far for a branch.
    jmp mix_loop
:
.else
    bne mix_loop
.endif
    rts

.segment "CODE"

; ----------------------------------------------------------------------------------------------------------------------
; One frame of the mixer.
; ----------------------------------------------------------------------------------------------------------------------

.proc mix_frame
    lda mix_wait
    beq read
    dec mix_wait
    jmp no_changes
read:
    ldy #0
next:
    lda (mix_ptr), y
    iny
    tax
    bmi end
    cmp #CMD_VOLUME
    bcs volume
    lda jump_hi, x
    pha
    lda jump_lo, x
    pha
    rts
end:
    and #$7f
    sta mix_wait
    tya
    clc
    adc mix_ptr+0
    sta mix_ptr+0
    bcc no_changes
    inc mix_ptr+1
no_changes:
    jmp mix_bytes

volume:                     ; The command is still in X.
    and #$0f
    sta tmp
    txa
    lsr
    lsr
    lsr
    lsr
    tax                     ; Voice + 2.
    lda tmp
    sta meters_now - (CMD_VOLUME >> 4), x
    lda set_volume_hi - (CMD_VOLUME >> 4), x
    pha
    lda set_volume_lo - (CMD_VOLUME >> 4), x
    pha
    ldx tmp
    rts
.endproc

.repeat ::NUM_VOICES, v
.ident(.sprintf("set_volume%d", v)):
    lda volume_lo, x
    sta .ident(.sprintf("volume%d", v))+1
    lda volume_hi, x
    sta .ident(.sprintf("volume%d", v))+2
    jmp mix_next
.endrepeat
set_volume_lo:
.repeat ::NUM_VOICES, v
    .byte <(.ident(.sprintf("set_volume%d", v)) - 1)
.endrepeat
set_volume_hi:
.repeat ::NUM_VOICES, v
    .byte >(.ident(.sprintf("set_volume%d", v)) - 1)
.endrepeat

.segment "RAM"
meters_now:  .res NUM_VOICES ; Volumes that the mixer has right now.
.segment "CODE"

mix_next = mix_frame::next

.repeat ::NUM_VOICES, v
.ident(.sprintf("cmd_step%d", v)):
    lda (mix_ptr), y
    iny
    sta .ident(.sprintf("step_lo%d", v))+1
    lda (mix_ptr), y
    iny
    sta .ident(.sprintf("step_hi%d", v))+1
    jmp mix_next

.ident(.sprintf("cmd_phase%d", v)):
    lda #0
    sta ph_lo+v
    sta ph_hi+v
    jmp mix_next

.ident(.sprintf("cmd_wave%d", v)):         ; Bank and position (64 bytes each).
.scope
    jsr find_wave
    ldx #0
    ldy #0
copy:
    lda (tmp), y
    iny
    sta waves+v*256+0, x
    sta waves+v*256+1, x
    sta waves+v*256+2, x
    sta waves+v*256+3, x
    inx
    inx
    inx
    inx
    bne copy
    jmp wave_done
.endscope
.endrepeat

.proc find_wave
    lda (mix_ptr), y
    iny
    sta MMC5_PRG_A000
    lda #0
    sta tmp+0
    lda (mix_ptr), y
    iny
    sty tmp_y
    lsr
    ror tmp+0
    lsr
    ror tmp+0
    ora #$a0
    sta tmp+1
    rts
.endproc

.proc wave_done
    lda smp_bank
    sta MMC5_PRG_A000
    ldy tmp_y
    jmp mix_next
.endproc

.proc cmd_sample            ; Number of sample.
    lda (mix_ptr), y
    iny
    sty tmp_y
    ldy #INFO_BANK
    sty MMC5_PRG_A000
    ldy #0
    sty tmp+1
    asl
    asl
    rol tmp+1
    asl
    rol tmp+1
    sta tmp+0
    lda tmp+1
    clc
    adc #>info_smp
    sta tmp+1
    ldy #5
:   lda (tmp), y
    sta smp_first, y
    dey
    bpl :-
    jsr sample_begin
    ldy tmp_y
    jmp mix_next
.endproc

.proc cmd_sample_stop
    sty tmp_y
    jsr sample_stop
    ldy tmp_y
    jmp mix_next
.endproc

.proc cmd_bank              ; The list goes on at the start of the next bank.
    inc mix_bank
    lda mix_bank
    sta MMC5_PRG_8000
    lda #<$8000
    sta mix_ptr+0
    lda #>$8000
    sta mix_ptr+1
    ldy #0
    jmp mix_next
.endproc

.proc cmd_jump              ; Bank and address.
    lda (mix_ptr), y
    iny
    sta tmp
    lda (mix_ptr), y
    iny
    tax
    lda (mix_ptr), y
    stx mix_ptr+0
    sta mix_ptr+1
    lda tmp
    sta mix_bank
    sta MMC5_PRG_8000
    ldy #0
    jmp mix_next
.endproc

.define COMMANDS cmd_sample-1, cmd_sample_stop-1, cmd_bank-1, cmd_jump-1
.macro VOICE_COMMANDS name, shift
.repeat ::NUM_VOICES, v
    .byte <((.ident(.sprintf("%s%d", name, v)) - 1) >> shift)
.endrepeat
.endmacro
jump_lo:
    VOICE_COMMANDS "cmd_step", 0
    VOICE_COMMANDS "cmd_wave", 0
    VOICE_COMMANDS "cmd_phase", 0
    .lobytes COMMANDS
jump_hi:
    VOICE_COMMANDS "cmd_step", 8
    VOICE_COMMANDS "cmd_wave", 8
    VOICE_COMMANDS "cmd_phase", 8
    .hibytes COMMANDS

volume_lo:
.repeat 16, i
    .byte <(volume_table + i * 32)
.endrepeat
volume_hi:
.repeat 16, i
    .byte >(volume_table + i * 32)
.endrepeat

; ----------------------------------------------------------------------------------------------------------------------
; Samples : one value per byte that the DPCM channel plays. They can take several banks.
; ----------------------------------------------------------------------------------------------------------------------

.proc sample_begin
    lda smp_first+0
    sta smp_bank
    lda smp_first+1
    sta smp+0
    lda smp_first+2
    sta smp+1
    lda smp_first+3
    sta smp_rest+0
    lda smp_first+4
    sta smp_rest+1
    lda #1
    sta smp_on
.endproc                    ; Goes on.
.proc sample_bank           ; How many values are left in this bank.
    lda smp_bank
    sta MMC5_PRG_A000
    sec
    lda #<$c000
    sbc smp+0
    sta smp_left+0
    lda #>$c000
    sbc smp+1
    sta smp_left+1
    sec
    lda smp_rest+0
    sbc smp_left+0
    tax
    lda smp_rest+1
    sbc smp_left+1
    bcc last
    stx smp_rest+0
    sta smp_rest+1
    rts
last:
    lda smp_rest+0
    sta smp_left+0
    lda smp_rest+1
    sta smp_left+1
    lda #0
    sta smp_rest+0
    sta smp_rest+1
    rts
.endproc

.proc sample_stop
    lda #0
    sta smp_on
    lda #<silence
    sta smp+0
    lda #>silence
    sta smp+1
    rts
.endproc

; ----------------------------------------------------------------------------------------------------------------------

.proc mix_bytes
    ; The meters of this frame.
    lda gen
    and #15
    asl
    asl
    asl
    tax
.repeat ::NUM_VOICES, v
    lda meters_now+v
    sta meter_ring+v, x
.endrepeat
    lda smp_on
    beq :+
    lda #13
:   sta meter_ring+NUM_VOICES, x

    ; How many bytes the DPCM channel is going to take.
    lda bytes_min
    sta left
    clc
    lda gen_acc+0
    adc acc_add+0
    sta gen_acc+0
    lda gen_acc+1
    adc acc_add+1
    sta gen_acc+1
    sec
    lda gen_acc+0
    sbc acc_byte+0
    tax
    lda gen_acc+1
    sbc acc_byte+1
    bcc turn
    stx gen_acc+0
    sta gen_acc+1
    inc left

turn:                       ; Until the end of the frame, of the ring or of the sample.
    lda left
    ldx out_left+1
    bne :+
    cmp out_left+0
    bcc :+
    lda out_left+0
:   ldx smp_on
    beq :+
    ldx smp_left+1
    bne :+
    cmp smp_left+0
    bcc :+
    lda smp_left+0
:   sta count
    eor #$ff
    clc
    adc #1
    sta idx                 ; Counts up to 256.

    sec
    lda out+0
    sbc idx
    sta ring_write+1
    sta level_write+1
    lda out+1
    sbc #0
    sta ring_write+2
    clc
    adc #>(LEVELS - RING)
    sta level_write+2
    sec
    lda smp+0
    sbc idx
    sta smp_read+1
    lda smp+1
    sbc #0
    sta smp_read+2

    jsr mix_loop

    clc
    lda out+0
    adc count
    sta out+0
    bcc :+
    inc out+1
:   sec
    lda out_left+0
    sbc count
    sta out_left+0
    bcs :+
    dec out_left+1
:   ora out_left+1
    bne :+
    jsr ring_begin
:
    lda smp_on
    beq sample_ok
    clc
    lda smp+0
    adc count
    sta smp+0
    bcc :+
    inc smp+1
:   sec
    lda smp_left+0
    sbc count
    sta smp_left+0
    bcs :+
    dec smp_left+1
:   ora smp_left+1
    bne sample_ok
    lda smp_rest+0
    ora smp_rest+1
    beq sample_end
    inc smp_bank
    lda #<$a000
    sta smp+0
    lda #>$a000
    sta smp+1
    jsr sample_bank
    jmp sample_ok
sample_end:
    lda smp_first+5
    beq :+
    jsr sample_begin
    jmp sample_ok
:   jsr sample_stop
sample_ok:
    sec
    lda left
    sbc count
    sta left
    beq :+
    jmp turn
:   inc gen
    rts
.endproc

.proc ring_begin
    lda #<RING
    sta out+0
    lda #>RING
    sta out+1
    lda #<RING_LEN
    sta out_left+0
    lda #>RING_LEN
    sta out_left+1
    rts
.endproc

; ----------------------------------------------------------------------------------------------------------------------
; Every frame : picture, gamepad, registers of the 2A03.
; ----------------------------------------------------------------------------------------------------------------------

.proc nmi
    pha
    txa
    pha
    tya
    pha
    lda nmi_mode
    bne :+
    inc nmi_flag
    pla
    tay
    pla
    tax
    pla
    rti
:
    ; Is there time to read the gamepad before the DPCM channel reads memory? It takes 170 cycles.
    lda play_acc+1
    cmp #1
    bcc pad_low
    bne no_pad
    lda play_acc+0
    cmp #<(256 + 100)
    bcs no_pad
    bcc read_pad
pad_low:
    lda play_acc+0
    cmp #80
    bcs read_pad
no_pad:
    lda #>oam
    sta $4014
    lda upload
    bne send
    jmp picture_done
read_pad:
    lda #1
    sta $4016
    sta pad_new
    lsr
    sta $4016
:   lda $4016
    and #3
    cmp #1
    rol pad_new
    bcc :-
    lda #1
    sta pad_got
    lda #>oam
    sta $4014
    jmp picture_done        ; No time for the rest of the picture.

send:
    ldx $2002
    ldx upload_adr+1
    stx $2006
    ldx upload_adr+0
    stx $2006
    cmp #2
    beq to_name
    cmp #4
    bne :+
to_name:
    jmp name
:   tsx
    stx save_sp
    ldx #$ff
    txs
.repeat 128
    pla
    sta $2007
.endrepeat
    ldx save_sp
    txs
    jmp uploaded
name:
    ldx #0
:   lda name_buf, x
    sta $2007
    inx
    cpx #28
    bne :-
    lda upload
    cmp #4
    beq uploaded
    lda #$3f
    sta $2006
    lda #0
    sta $2006
    lda theme
    asl
    asl
    asl
    asl
    asl
    tax
    ldy #32
:   lda themes, x
    sta $2007
    inx
    dey
    bne :-
    lda upload_adr+1        ; In the next frame, the name on the other screen.
    eor #4
    sta upload_adr+1
    lda #4
    sta upload
    bne picture_done
uploaded:
    lda upload
    cmp #3
    bne :+
    lda shown
    eor #1
    sta shown
:   lda #0
    sta upload
picture_done:
    lda #0
    sta $2005
    sta $2005
    lda shown
    ora #$88
    sta $2000

    ; Registers of the 2A03.
    lda reg_lock
    bne regs_done
    lda reg_wait
    beq :+
    dec reg_wait
    jmp regs_done
:   lda reg_bank
    sta MMC5_PRG_8000
    ldy #0
next:
    lda (reg_ptr), y
    bmi end
    iny
    cmp #$18
    bcs special
    tax
    lda (reg_ptr), y
    iny
    sta $4000, x
    sta regs, x
    jmp next
special:
    bne jump
    inc reg_bank
    lda reg_bank
    sta MMC5_PRG_8000
    ldy #<$8000
    sty reg_ptr+0
    lda #>$8000
    sta reg_ptr+1
    bne next                ; Always, and Y is 0.
jump:
    lda (reg_ptr), y
    sta reg_bank
    iny
    lda (reg_ptr), y
    tax
    iny
    lda (reg_ptr), y
    sta reg_ptr+1
    stx reg_ptr+0
    lda reg_bank
    sta MMC5_PRG_8000
    ldy #0
    jmp next
end:
    and #$7f
    sta reg_wait
    iny
    tya
    clc
    adc reg_ptr+0
    sta reg_ptr+0
    bcc :+
    inc reg_ptr+1
:   lda mix_bank
    sta MMC5_PRG_8000
regs_done:
    jsr advance_play
    inc play
    inc nmi_flag
    pla
    tay
    pla
    tax
    pla
irq:
    rti
.endproc

.proc advance_play          ; Where the DPCM channel will be in the next frame.
    lda bytes_min
    sta play_bytes
    clc
    lda play_acc+0
    adc acc_add+0
    sta play_acc+0
    lda play_acc+1
    adc acc_add+1
    sta play_acc+1
    sec
    lda play_acc+0
    sbc acc_byte+0
    tax
    lda play_acc+1
    sbc acc_byte+1
    bcc :+
    stx play_acc+0
    sta play_acc+1
    inc play_bytes
:   clc
    lda play_pos+0
    adc play_bytes
    sta play_pos+0
    bcc :+
    inc play_pos+1
:   sec
    lda play_pos+0
    sbc #<RING_LEN
    tax
    lda play_pos+1
    sbc #>RING_LEN
    bcc :+
    stx play_pos+0
    sta play_pos+1
:   rts
.endproc
.segment "RAM"
play_bytes: .res 1
.segment "CODE"

; ----------------------------------------------------------------------------------------------------------------------
; Start.
; ----------------------------------------------------------------------------------------------------------------------

.proc reset
    sei
    cld
    ldx #$40
    stx $4017
    ldx #$ff
    txs
    inx
    stx $2000
    stx $2001
    stx $4010
    stx $4015

    lda #3
    sta MMC5_PRG_MODE
    lda #0
    sta MMC5_CHR_MODE
    sta MMC5_EXRAM
    sta $5200               ; No split,
    sta $5204               ; no interrupts,
    sta $5010               ; no sound of its own.
    sta $5015
    sta $512b
    sta $5127
    sta MMC5_PRG_C000       ; RAM.
    lda #WAVE_BANK
    sta MMC5_RAM_6000
    lda #4
    sta MMC5_NAMETABLE      ; 2 screens, side by side.
    lda #2
    sta MMC5_PROTECT1
    lda #1
    sta MMC5_PROTECT2
    lda #INFO_BANK
    sta MMC5_PRG_A000
    sta MMC5_PRG_8000

    bit $2002
:   bit $2002
    bpl :-

    ldx #0
    txa
:   sta $00, x
    sta $0100, x
    sta $0200, x
    sta $0300, x
    sta $0400, x
    sta $0500, x
    sta $0600, x
    sta $0700, x
    inx
    bne :-

.if ::WAVE_BANK
    ldx #0                  ; The RAM of the cartridge starts with anything.
    txa
:
.repeat ::NUM_VOICES, v
    sta waves+v*256, x
.endrepeat
    inx
    bne :-
.endif

    ; What console is it? Counts the time between two frames.
    bit $2002
:   bit $2002
    bpl :-
    ldx #0
    ldy #0
:   inx
    bne :+
    iny
:   bit $2002
    bpl :--
    tya
    sec
    sbc #9
    cmp #3
    bcc :+
    lda #0
:   sta region
    tax
    lda region_bytes, x
    sta bytes_min
    lda region_add_lo, x
    sta acc_add+0
    lda region_add_hi, x
    sta acc_add+1
    lda region_byte_lo, x
    sta acc_byte+0
    lda region_byte_hi, x
    sta acc_byte+1

    ; The mixer goes to RAM.
    ldx #0
:   lda __RAMCODE_LOAD__, x
    sta __RAMCODE_RUN__, x
    inx
    bne :-

    ; Fills the ring with silence.
    lda #>RING
    sta tmp+1
    ldy #0
    sty tmp+0
    ldx #$10
    lda #$55
:   sta (tmp), y
    iny
    bne :-
    inc tmp+1
    dex
    bne :-
    ldx #$10
    lda #64
:   sta (tmp), y
    iny
    bne :-
    inc tmp+1
    dex
    bne :-

    ; Screen.
    bit $2002
    lda #$20
    sta $2006
    lda #$00
    sta $2006
    lda #<info_nam
    sta tmp+0
screens:                    ; Twice.
    lda #>info_nam
    sta tmp+1
    ldx #4
:   lda (tmp), y
    sta $2007
    iny
    bne :-
    inc tmp+1
    dex
    bne :-
    inc shown
    lda shown
    cmp #2
    bne screens
    stx shown
    lda info_songs
    sta num_songs
    lda #SCREEN_BANK
    sta MMC5_PRG_A000
    jsr init_sprites

    ; Sound : the DAC goes up slowly, so that it can't be heard.
    ldx #0
:   stx $4011
    ldy #0
:   dey
    bne :-
    inx
    cpx #65
    bne :--
    ldx #64
    stx level
    lda #$0f
    sta $4015
    lda #$30
    sta $4000
    sta $4004
    sta $400c
    lda #$08
    sta $4001
    sta $4005
    lda #$80
    sta $4008
    lda #0
    sta $400f

    jsr ring_begin
    lda #<(RING + LEAD_IN)
    sta out+0
    lda #<(RING_LEN - LEAD_IN)
    sta out_left+0
    jsr sample_stop         ; A frame of silence, the one where the DPCM channel starts.
    inc mix_wait
    jsr mix_frame
    inc play
    lda #0
    jsr set_song

    ; The first frames.
:   jsr mix_frame
    lda gen
    cmp #AHEAD
    bne :-

    ; The picture is never turned off again.
    bit $2002
:   bit $2002
    bpl :-
    lda #$3f
    sta $2006
    lda #0
    sta $2006
    ldx #0
:   lda themes, x
    sta $2007
    inx
    cpx #32
    bne :-
    lda #0
    sta $2005
    sta $2005
    lda #$88
    sta $2000
    lda #$1e
    sta $2001
    jsr start_dpcm
    jmp main
.endproc

region_bytes:   .byte 68, 83, 82
region_add_lo:  .byte <809, <95, <80
region_add_hi:  .byte >809, >95, >80
region_byte_lo: .byte <864, <800, <864
region_byte_hi: .byte >864, >800, >864
region_turns:   .byte 432/16-1, 400/16-1, 432/16-1

; The DPCM channel takes a byte every 432 cycles (400 in PAL), but nobody knows when : the counter never stops. This plays
; a short sample to find it out, and then waits for a frame where that happens just at the beginning.
.proc start_dpcm
    lda #0
    sta nmi_flag
:   lda nmi_flag            ; 2 frames, the first one can be short.
    cmp #2
    bcc :-
    lda #$0f
    sta $4010
    lda #0
    sta $4012
    lda #1                  ; 17 bytes of silence.
    sta $4013
    ldx region
    ldy region_turns, x
    sty tmp
    lda #0
    sta nmi_flag
    lda #$1f
    sta $4015
    lda #$10
:   bit $4015
    bne :-                  ; It just took the last one.
    ldx tmp
turn:                       ; 16 cycles, X goes from "tmp" to 0 every byte.
    dex
    bpl wait2
    ldx tmp
    jmp turn2
wait2:
    nop
    bit tmp
turn2:
    lda nmi_flag
    beq turn
    ; Half cycles since the last byte : (tmp - X) * 32, and what it takes to get here.
    stx tmp2
    sec
    lda tmp
    sbc tmp2
    sta tmp2
    lda #0
    sta play_acc+0
    lda tmp2
    lsr
    ror play_acc+0
    lsr
    ror play_acc+0
    lsr
    ror play_acc+0
    sta play_acc+1
frame:                      ; Every frame it moves a bit.
    lda nmi_flag
:   cmp nmi_flag
    beq :-
    jsr advance_play
    lda play_acc+1
    bne frame
    lda play_acc+0
    cmp #100
    bcs frame
    lda #0
    sta play_pos+0
    sta play_pos+1
    lda #$4f
    sta $4010
    lda #$ff
    sta $4013
    lda #$1f
    sta $4015
    lda #1
    sta nmi_mode
    rts
.endproc

; ----------------------------------------------------------------------------------------------------------------------
; Songs.
; ----------------------------------------------------------------------------------------------------------------------

.proc set_song              ; A : number of song.
    sta song
    lda #1
    sta reg_lock
    lda #$30
    sta $4000
    sta $4004
    sta $400c
    sta regs+0
    sta regs+4
    sta regs+12
    lda #$80
    sta $4008
    sta regs+8

    ldx #NUM_VOICES-1
:   lda #0
    sta ph_lo, x
    sta ph_hi, x
    sta meters_now, x
    dex
    bpl :-
.repeat ::NUM_VOICES, v
    sta .ident(.sprintf("step_lo%d", v))+1
    sta .ident(.sprintf("step_hi%d", v))+1
.endrepeat
    lda #<volume_table
.repeat ::NUM_VOICES, v
    sta .ident(.sprintf("volume%d", v))+1
.endrepeat
    lda #>volume_table
.repeat ::NUM_VOICES, v
    sta .ident(.sprintf("volume%d", v))+2
.endrepeat
    jsr sample_stop

    lda #INFO_BANK
    sta MMC5_PRG_A000
    sta smp_bank
    lda song                ; 64 bytes each.
    ldx #0
    stx tmp+0
    lsr
    ror tmp+0
    lsr
    ror tmp+0
    clc
    adc #>info_list
    sta tmp+1
    ldy #27
:   lda (tmp), y
    sta name_buf, y
    dey
    bpl :-
    ldy #SONG_MIX
    lda (tmp), y
    sta mix_bank
    sta MMC5_PRG_8000
    iny
    lda (tmp), y
    sta mix_ptr+0
    iny
    lda (tmp), y
    sta mix_ptr+1
    iny
    lda (tmp), y
    sta reg_bank
    iny
    lda (tmp), y
    sta reg_ptr+0
    iny
    lda (tmp), y
    sta reg_ptr+1
    lda #0
    sta mix_wait
again:                      ; The registers start when the frame that is mixed next is played.
    lda play
    sta tmp
    sec
    lda gen
    sbc tmp
    sta reg_wait
    lda #0
    sta reg_lock
    lda play
    cmp tmp
    beq :+
    lda #1
    sta reg_lock
    bne again
:   rts
.endproc

.proc show_song
:   lda upload
    bne :-
    lda #<($2000 + 17 * 32 + 2)
    sta upload_adr+0
    lda #>($2000 + 17 * 32 + 2)
    sta upload_adr+1
    lda #2
    sta upload
    rts
.endproc

; ----------------------------------------------------------------------------------------------------------------------

.proc main
    jsr show_song
loop:
    sec
    lda gen
    sbc play
    cmp #AHEAD
    bcs :+
    jsr mix_frame
    jmp loop
:
    lda play                ; Once per frame, when the mixer has nothing to do.
    cmp last_play
    beq loop
    sta last_play
    jsr do_pad
    lda #SCREEN_BANK
    sta MMC5_PRG_A000
    jsr do_meters
    jsr do_scope
    lda smp_bank
    sta MMC5_PRG_A000
    jmp loop
.endproc

.proc do_pad
    lda pad_got
    beq done
    lda #0
    sta pad_got
    lda pad_new             ; Twice the same, to be sure.
    cmp pad
    sta pad
    bne done
    eor pad_prev
    and pad
    ldx pad
    stx pad_prev
    tax
    and #$01                ; Right.
    beq :+
    lda song
    cmp num_songs
    bcc next_song
    lda #0
    beq new_song
next_song:
    adc #1
    bne new_song
:   txa
    and #$02                ; Left.
    beq :+
    lda song
    bne prev_song
    lda num_songs
    jmp new_song
prev_song:
    sec
    sbc #1
new_song:
    jsr set_song
    jmp show_song
:   txa
    and #$90                ; Start or A.
    beq :+
    lda song
    jmp new_song
:   txa
    and #$6c                ; The rest : colors.
    beq done
    inc theme
    lda theme
    cmp #NUM_THEMES
    bcc :+
    lda #0
    sta theme
:   jmp show_song
done:
    rts
.endproc

.segment "SCREEN"

; ----------------------------------------------------------------------------------------------------------------------
; Oscilloscope : what the DPCM channel is really playing.
; ----------------------------------------------------------------------------------------------------------------------

.proc do_scope
    lda upload
    bne quit
    lda half
    beq upper
    jmp lower
quit:
    rts
upper:
    ; Looks for the place where the wave goes up through the middle, so that it stands still.
    clc
    lda play_pos+0
    sta tmp+0
    lda play_pos+1
    adc #>LEVELS
    sta tmp+1
    ldy #0
    ldx #80
low:
    lda (tmp), y
    cmp #62
    bcc high
    jsr next_level
    dex
    bne low
    beq found
high:
    lda (tmp), y
    cmp #66
    bcs found
    jsr next_level
    dex
    bne high
found:
    ldx #0
:   lda (tmp), y
    sta heights, x
    jsr next_level
    inx
    cpx #64
    bne :-
    lda #<($2000 + 8 * 32)
    sta upload_adr+0
    lda shown
    eor #1
    asl
    asl
    ora #>($2000 + 8 * 32)
    sta upload_adr+1

.macro COLUMN table, column
.scope
    ldx heights + column * 2
    ldy heights + column * 2 + 1
.repeat 4, r
    lda table + r * 256, x      ; Left half of the tile, and right half.
    adc table + r * 256 + 128, y
    sta picture + r * 32 + column
.endrepeat
.endscope
.endmacro

    clc
.repeat 32, c
    COLUMN scope_up, c
.endrepeat
    lda #1
    sta half
    sta upload
    rts
lower:
    lda #<($2000 + 12 * 32)
    sta upload_adr+0
    lda shown
    eor #1
    asl
    asl
    ora #>($2000 + 12 * 32)
    sta upload_adr+1
    clc
.repeat 32, c
    COLUMN scope_down, c
.endrepeat
    lda #0
    sta half
    lda #3
    sta upload
    rts
.endproc

.proc next_level
    inc tmp+0
    bne :+
    inc tmp+1
:   lda tmp+1
    cmp #>(LEVELS + RING_LEN)
    bcc :+
    lda tmp+0
    cmp #<(LEVELS + RING_LEN)
    bcc :+
    lda #<LEVELS
    sta tmp+0
    lda #>LEVELS
    sta tmp+1
:   rts
.endproc

; ----------------------------------------------------------------------------------------------------------------------
; Meters : 7 sprites each, 14 lights. With more than 3 voices, there are two of them in each meter.
; ----------------------------------------------------------------------------------------------------------------------

.proc init_sprites
    ldx #0
    lda #$ff
:   sta oam, x
    inx
    bne :-
    ldx #0
    ldy #0
channel:
    lda #20 * 8 - 1
    sta tmp
row:
    lda tmp
    sta oam+0, x
    clc
    adc #8
    sta tmp
    lda #0
    sta oam+1, x
    lda tmp                 ; Colors by height.
    sec
    sbc #20 * 8 - 1 + 8
    lsr
    lsr
    lsr
    sty tmp2
    tay
    lda row_colors, y
    ldy tmp2
    sta oam+2, x
    lda meter_x, y
    sta oam+3, x
    inx
    inx
    inx
    inx
    lda tmp
    cmp #27 * 8 - 1
    bne row
    iny
    cpy #NUM_COLS
    bne channel
    rts
row_colors: .byte 2, 2, 1, 1, 1, 0, 0
meter_x:    .byte 16, 48, 80, 112 ; See make_poly_gfx.py.
.if ::VOICE_COLS = 1
    .byte 172
.elseif ::VOICE_COLS = 2
    .byte 156, 188
.else
    .byte 148, 172, 196
.endif
    .byte 224
.endproc

.proc do_meters
    ldx #0
    lda regs+0
    and #15
    jsr set_meter
    lda regs+4
    and #15
    jsr set_meter
    lda regs+8
    and #$7f
    beq :+
    lda #12
:   jsr set_meter
    lda regs+12
    and #15
    jsr set_meter
    lda play
    and #15
    asl
    asl
    asl
    sta tmp2
.repeat ::NUM_VOICES + 1, i
    ldy tmp2
    lda meter_ring + i, y
    jsr set_meter
.endrepeat
.repeat ::NUM_COLS, c
.if ::PAIRS .and c >= 4 .and c < ::NUM_COLS - 1
    ldx meters + 4 + (c - 4) * 2
.if (c - 4) * 2 + 1 < ::NUM_VOICES
    ldy meters + 4 + (c - 4) * 2 + 1
.else
    ldy #0
.endif
    clc
.repeat 7, r
    lda pair_tiles + r * 16, x
    adc meter_tiles + r * 16, y
    sta oam + (c * 7 + r) * 4 + 1
.endrepeat
.else
.if c < 4
    ldx meters + c
.else
    ldx meters + NUM_METERS - NUM_COLS + c
.endif
.repeat 7, r
    lda meter_tiles + r * 16, x
    sta oam + (c * 7 + r) * 4 + 1
.endrepeat
.endif
.endrepeat
    rts
.endproc

.proc set_meter             ; Goes up at once and falls slowly.
    ldy meters, x
    beq :+
    dey
:   sty tmp
    cmp tmp
    bcs :+
    lda tmp
:   sta meters, x
    inx
    rts
.endproc

meter_tiles:                ; For each sprite, from top to bottom, and each volume.
.repeat 7, r
.repeat 16, v
.if v >= (7 - r) * 2
    .byte 2
.elseif v = (7 - r) * 2 - 1
    .byte 1
.else
    .byte 0
.endif
.endrepeat
.endrepeat

.if ::PAIRS
pair_tiles:                 ; The tiles with two meters : 3 + left * 3 + right.
.repeat 7, r
.repeat 16, v
.if v >= (7 - r) * 2
    .byte 9
.elseif v = (7 - r) * 2 - 1
    .byte 6
.else
    .byte 3
.endif
.endrepeat
.endrepeat
.endif

; Tiles of the oscilloscope for each level of the DAC : 4 rows, left half and right half of the tile. 2 levels are a pixel.
.macro SCOPE_ROW base, distance, down
.repeat 2, side
.repeat 128, l
.if down
    .local h
    h .set (63 - l) / 2 + 1
    .if l > 62
        h .set 0
    .endif
.else
    .local h
    h .set (l - 64) / 2 + 1    ; The silence, 64, is a thin line.
    .if l < 64
        h .set 0
    .endif
.endif
    .if h .mod 8 = 0 .and h > 0
        h .set h - 1
    .endif
    h .set h - distance * 8
    .if h < 0
        h .set 0
    .endif
    .if h > 8
        h .set 8
    .endif
    .if side = 0
        .byte base + h * 9
    .else
        .byte h
    .endif
.endrepeat
.endrepeat
.endmacro

.align 256
scope_up:
    SCOPE_ROW SCOPE_UP, 3, 0
    SCOPE_ROW SCOPE_UP, 2, 0
    SCOPE_ROW SCOPE_UP, 1, 0
    SCOPE_ROW SCOPE_UP, 0, 0
scope_down:
    SCOPE_ROW SCOPE_DOWN, 0, 1
    SCOPE_ROW SCOPE_DOWN, 1, 1
    SCOPE_ROW SCOPE_DOWN, 2, 1
    SCOPE_ROW SCOPE_DOWN, 3, 1

.segment "CODE"

; Colors : text, outside and inside of the wave, title. Then the lights : low, middle, high.
themes:
    .byte $0f,$0c,$21,$30, $0f,$02,$14,$34, $0f,$01,$12,$3c, $0f,$03,$24,$34
    .byte $0f,$0f,$11,$31, $0f,$0f,$14,$34, $0f,$0f,$25,$35, $0f,$0f,$0f,$0f
    .byte $0f,$08,$27,$30, $0f,$07,$16,$37, $0f,$07,$27,$38, $0f,$06,$16,$27
    .byte $0f,$0f,$18,$38, $0f,$0f,$27,$37, $0f,$0f,$16,$26, $0f,$0f,$0f,$0f
    .byte $0f,$0b,$2a,$30, $0f,$0b,$1b,$3b, $0f,$0a,$2a,$3a, $0f,$0b,$2b,$3b
    .byte $0f,$0f,$1a,$3a, $0f,$0f,$2a,$39, $0f,$0f,$28,$38, $0f,$0f,$0f,$0f
    .byte $0f,$2d,$10,$30, $0f,$2d,$10,$30, $0f,$2d,$00,$30, $0f,$00,$10,$30
    .byte $0f,$0f,$00,$10, $0f,$0f,$10,$30, $0f,$0f,$30,$30, $0f,$0f,$0f,$0f

.import __RAMCODE_LOAD__, __RAMCODE_RUN__

.segment "VECTORS"
    .word nmi
    .word reset
    .word nmi::irq

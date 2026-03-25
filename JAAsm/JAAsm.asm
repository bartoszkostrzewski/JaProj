.DATA
    ALIGN 16
    mask180 DB 28,29,30,31, 24,25,26,27, 20,21,22,23, 16,17,18,19
            DB 12,13,14,15, 8,9,10,11, 4,5,6,7, 0,1,2,3

.CODE
public MyRotateProcASM

MyRotateProcASM PROC
    ; --- PROLOG ---
    push rbp
    mov rbp, rsp
    push rbx
    push rsi
    push rdi
    push r12
    push r13
    push r14
    push r15

    ; --- ODBIERANIE PARAMETRÓW ---
    mov r10d, dword ptr [rbp + 48]  ; inStride
    mov r11d, dword ptr [rbp + 56]  ; outStride
    mov eax,  dword ptr [rbp + 64]  ; angle
    mov r12d, dword ptr [rbp + 72]  ; startY
    mov r13d, dword ptr [rbp + 80]  ; endY

    movsxd r10, r10d
    movsxd r11, r11d
    movsxd r8, r8d
    movsxd r9, r9d
    movsxd r12, r12d
    movsxd r13, r13d

    cmp eax, 90
    je Loop_90
    cmp eax, 180
    je Loop_180
    cmp eax, 270
    je Loop_270
    jmp Finished

; =========================================================
; SEKCJA: 90 STOPNI - OPTYMALNA TRANSPOZYCJA (BEZ SHUFFLE)
; =========================================================
Loop_90:
    lea rax, [r12 + 4]
    cmp rax, r13
    jg Scalar_90_Tail_Y

    mov rax, r12
    imul rax, r10
    lea rsi, [rcx + rax]     ; rsi = adres bazowy wiersza Y (wejście)

    xor r14, r14
Inner_90_Vector:
    lea rax, [r14 + 4]
    cmp rax, r8
    jg Inner_90_Scalar_X

    ; --- ODCZYT BLOKU 4x4 ---
    lea rbx, [rsi + r14 * 4] 
    vmovups xmm0, xmmword ptr [rbx]           ; Wiersz Y
    add rbx, r10
    vmovups xmm1, xmmword ptr [rbx]           ; Wiersz Y+1
    add rbx, r10
    vmovups xmm2, xmmword ptr [rbx]           ; Wiersz Y+2
    add rbx, r10
    vmovups xmm3, xmmword ptr [rbx]           ; Wiersz Y+3

    ; --- TRANSPOZYCJA ZINTEGROWANA Z ROTACJĄ ---
    ; Miksujemy wiersze w kolejności: (3 z 2) oraz (1 z 0)
    ; Sprawia to, że piksele z dołu (D, C) trafiają na początek rejestrów.
    vunpcklps xmm4, xmm3, xmm2                ; xmm4 = [C1, D1, C0, D0]
    vunpckhps xmm5, xmm3, xmm2                ; xmm5 = [C3, D3, C2, D2]
    vunpcklps xmm6, xmm1, xmm0                ; xmm6 = [A1, B1, A0, B0]
    vunpckhps xmm7, xmm1, xmm0                ; xmm7 = [A3, B3, A2, B2]

    ; Łączenie par w gotowe wiersze wyjściowe
    vshufps xmm8,  xmm4, xmm6, 01000100b      ; xmm8  = [A0, B0, C0, D0] -> Nowy Wiersz 0
    vshufps xmm9,  xmm4, xmm6, 11101110b      ; xmm9  = [A1, B1, C1, D1] -> Nowy Wiersz 1
    vshufps xmm10, xmm5, xmm7, 01000100b      ; xmm10 = [A2, B2, C2, D2] -> Nowy Wiersz 2
    vshufps xmm11, xmm5, xmm7, 11101110b      ; xmm11 = [A3, B3, C3, D3] -> Nowy Wiersz 3

    ; --- ZAPIS BLOKOWY ---
    ; Wyjście: [x * outStride + y * 4]
    mov rax, r14
    imul rax, r11
    lea rdi, [rdx + rax]                      ; rdi = baza wiersza wyjściowego (x)
    
    mov rax, r12
    lea rdi, [rdi + rax * 4]                  ; rdi = punkt [y, x] w wyjściu

    vmovups xmmword ptr [rdi], xmm8
    add rdi, r11
    vmovups xmmword ptr [rdi], xmm9
    add rdi, r11
    vmovups xmmword ptr [rdi], xmm10
    add rdi, r11
    vmovups xmmword ptr [rdi], xmm11

    add r14, 4
    jmp Inner_90_Vector

; --- SKALARNY OGON (Dla wymiarów niepodzielnych przez 4) ---
Inner_90_Scalar_X:
    cmp r14, r8
    jge Next_Y_90
    
    mov rax, r12
    imul rax, r10
    lea rbx, [rcx + rax]
    mov r15d, dword ptr [rbx + r14 * 4]
    
    mov rax, r14
    imul rax, r11
    lea rdi, [rdx + rax]
    
    mov rax, r9
    dec rax
    sub rax, r12
    mov dword ptr [rdi + rax * 4], r15d
    
    inc r14
    jmp Inner_90_Scalar_X

Next_Y_90:
    add r12, 4
    jmp Loop_90

Scalar_90_Tail_Y:
    cmp r12, r13
    jge Finished
    xor r14, r14
Scalar_90_Tail_X:
    cmp r14, r8
    jge Next_Scalar_Y_90
    
    mov rax, r12
    imul rax, r10
    lea rbx, [rcx + rax]
    mov r15d, dword ptr [rbx + r14 * 4]
    
    mov rax, r14
    imul rax, r11
    lea rdi, [rdx + rax]
    
    mov rax, r9
    dec rax
    sub rax, r12
    mov dword ptr [rdi + rax * 4], r15d
    
    inc r14
    jmp Scalar_90_Tail_X
Next_Scalar_Y_90:
    inc r12
    jmp Scalar_90_Tail_Y

; =========================================================
; SEKCJA: 180 STOPNI
; =========================================================
Loop_180:
    cmp r12, r13
    jge Finished
    xor r14, r14
    vmovdqu ymm8, ymmword ptr [mask180]

    mov rax, r12
    imul rax, r10
    lea rsi, [rcx + rax]

    mov rax, r9
    dec rax
    sub rax, r12
    imul rax, r11
    lea rdi, [rdx + rax]

Inner_180:
    mov rax, r8
    sub rax, r14
    cmp rax, 8
    jl Scalar_180_Tail
    
    vmovdqu ymm0, ymmword ptr [rsi + r14*4]
    vpshufb ymm0, ymm0, ymm8
    vperm2i128 ymm0, ymm0, ymm0, 01h
    
    mov rbx, r8
    sub rbx, r14
    sub rbx, 8
    vmovdqu ymmword ptr [rdi + rbx*4], ymm0
    add r14, 8
    jmp Inner_180

Scalar_180_Tail:
    cmp r14, r8
    jge Next_Y_180
    mov eax, [rsi + r14*4]
    mov rbx, r8
    dec rbx
    sub rbx, r14
    mov [rdi + rbx*4], eax
    inc r14
    jmp Scalar_180_Tail

Next_Y_180:
    inc r12
    jmp Loop_180

; =========================================================
; SEKCJA: 270 STOPNI
; =========================================================
Loop_270:
    cmp r12, r13
    jge Finished
    mov rax, r12
    imul rax, r10
    lea rsi, [rcx + rax]
    xor r14, r14
Inner_270:
    cmp r14, r8
    jge Next_Y_270
    mov eax, [rsi + r14*4]
    mov rbx, r8
    dec rbx
    sub rbx, r14
    imul rbx, r11
    lea rdi, [rdx + rbx]
    mov dword ptr [rdi + r12*4], eax
    inc r14
    jmp Inner_270
Next_Y_270:
    inc r12
    jmp Loop_270
     
Finished:
    vzeroupper
    pop r15
    pop r14
    pop r13
    pop r12
    pop rdi
    pop rsi
    pop rbx
    pop rbp
    ret
MyRotateProcASM endp
end
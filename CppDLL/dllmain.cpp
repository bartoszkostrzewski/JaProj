#include <windows.h>
#include "pch.h"

extern "C" __declspec(dllexport)
void MyRotateProcC(unsigned char* input, unsigned char* output,
    int width, int height,
    int inStride, int outStride,
    int angle, int startY, int endY)
{
    for (int y = startY; y < endY; ++y)
    {
        for (int x = 0; x < width; ++x)
        {
            // Każdy piksel = 4 bajty (BGRA)
            int inIndex = y * inStride + x * 4;
            int outIndex;

            if (angle == 90)
            {
                // Nowy rozmiar = height x width
                // X_out = height - 1 - y
                // Y_out = x
                outIndex = x * outStride + (height - 1 - y) * 4;
            }
            else if (angle == 180)
            {
                outIndex = (height - 1 - y) * outStride + (width - 1 - x) * 4;
            }
            else if (angle == 270)
            {
                outIndex = (width - 1 - x) * outStride + y * 4;
            }
            else
            {
                // Brak obrotu
                outIndex = y * outStride + x * 4;
            }

            // Kopia 4 bajtów BGRA
            output[outIndex] = input[inIndex];
            output[outIndex + 1] = input[inIndex + 1];
            output[outIndex + 2] = input[inIndex + 2];
            output[outIndex + 3] = input[inIndex + 3];
        }
    }
}

BOOL APIENTRY DllMain(
    HMODULE hModule,
    DWORD  ul_reason_for_call,
    LPVOID lpReserved
)
{
    return TRUE;
}

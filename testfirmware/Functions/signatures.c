/* Functions with random signatures, for the placement of arguments; written once by tools/prototype/rpc/test_rpc.py
   (random_source), without the variables. At the end: types that cannot be passed. */
#include <stdint.h>
typedef enum { A, B = 200 } Small; typedef enum { C = -3, D } Signed;
typedef union { float m0; } S0;
typedef struct { int16_t m0[3]; uint8_t m1; int16_t m2; uint64_t m3; int64_t m4[3]; } S1;
typedef struct { float m0; } S2;
typedef struct { uint8_t first; float m0; float m1[2]; } __attribute__((packed)) S3;
typedef struct { double m0[2]; } S4;
typedef struct { float m0[3]; } S5;
typedef struct { float m0[2]; S2 m1; int16_t m2; S5 m3; float m4; } S6;
typedef struct { double m0[3]; double m1[2]; double m2; } S7;
typedef struct { float m0; } S8;
typedef struct { _Bool m0[2]; S4 m1; S5 m2[2]; uint8_t m3; } S9;
typedef struct { double m0; double m1; double m2[2]; } S10;
typedef struct { double m0; double m1[2]; double m2; double m3; } S11;
typedef struct { float m0[3]; float m1[3]; float m2[2]; float m3; float m4; } S12;
typedef struct { int32_t m0; } S13;
typedef struct { uint8_t m0[3]; } S14;
typedef struct { uint8_t m0; uint8_t m1; uint8_t m2[2]; } S15;
typedef struct { Small m0; Signed m1; float m2; } S16;
typedef struct { float m0; float m1; float m2[2]; float m3; float m4; } S17;
typedef struct { double m0[2]; } S18;
typedef struct { uint8_t m0; } S19;
typedef struct { uint8_t m0; uint8_t m1[3]; } S20;
typedef union { float m0[3]; float m1; float m2; float m3[2]; float m4[3]; } S21;
typedef struct { uint8_t first; float m0[3]; float m1; float m2; float m3; } __attribute__((packed)) S22;
typedef struct { S1 m0; S2 m1; int8_t m2; S4 m3; uint64_t m4; } S23;
void * f0(S16 p0) { static void * result = {0}; return result; }
S20 f1(S15 p0, Small p1, S18 p2, float p3) { static S20 result = {0}; return result; }
S11 f2(S14 p0, void * p1, S14 p2, S10 p3, _Bool p4, int64_t p5, int64_t p6, S11 p7, S6 p8) { static S11 result = {0}; return result; }
int64_t f3(S13 p0, uint16_t p1, int64_t p2, uint16_t p3, S9 p4, S5 p5) { static int64_t result = {0}; return result; }
S12 f4(_Bool p0, _Bool p1, S18 p2) { static S12 result = {0}; return result; }
S1 f5(S11 p0, double p1) { static S1 result = {0}; return result; }
int8_t f6(void * p0, int32_t p1, S12 p2, S19 p3, int64_t p4, uint16_t p5, S18 p6) { static int8_t result = {0}; return result; }
double f7(void * p0) { static double result = {0}; return result; }
S8 f8(S15 p0, S14 p1, Small p2, S9 p3, uint16_t p4, double p5) { static S8 result = {0}; return result; }
S8 f9(void) { static S8 result = {0}; return result; }
S15 f10(S13 p0, S2 p1, S11 p2, S19 p3) { static S15 result = {0}; return result; }
Small f11(_Bool p0, S2 p1) { static Small result = {0}; return result; }
S21 f12(void) { static S21 result = {0}; return result; }
double f13(uint16_t p0, S4 p1, uint16_t p2, uint16_t p3, S21 p4, S14 p5, S16 p6, S17 p7) { static double result = {0}; return result; }
S16 f14(void) { static S16 result = {0}; return result; }
int32_t f15(double p0) { static int32_t result = {0}; return result; }
S23 f16(int32_t p0, void * p1, S9 p2, uint64_t p3, S20 p4, void * p5, S21 p6, S22 p7, int16_t p8) { static S23 result = {0}; return result; }
S21 f17(S10 p0) { static S21 result = {0}; return result; }
S3 f18(S17 p0, S4 p1, S0 p2, Small p3, S4 p4, void * p5, S0 p6, S9 p7, float p8) { static S3 result = {0}; return result; }
int32_t f19(S4 p0, int32_t p1, int8_t p2, S13 p3, S23 p4, S20 p5, int64_t p6) { static int32_t result = {0}; return result; }
S2 f20(Small p0, S16 p1, S0 p2, float p3, S6 p4, int32_t p5, void * p6, S7 p7) { static S2 result = {0}; return result; }
S3 f21(S12 p0, S18 p1) { static S3 result = {0}; return result; }
S19 f22(S17 p0, int8_t p1, S19 p2, S3 p3, int64_t p4, float p5, S0 p6, uint64_t p7, int64_t p8) { static S19 result = {0}; return result; }
S22 f23(S1 p0, S2 p1) { static S22 result = {0}; return result; }
S16 f24(S5 p0, Small p1, S0 p2) { static S16 result = {0}; return result; }
S5 f25(S0 p0, uint16_t p1, uint32_t p2, S11 p3, S1 p4, int16_t p5, int8_t p6) { static S5 result = {0}; return result; }
S12 f26(S0 p0, double p1) { static S12 result = {0}; return result; }
S7 f27(S11 p0, S19 p1, int8_t p2, uint64_t p3, int32_t p4, float p5, S18 p6, int16_t p7) { static S7 result = {0}; return result; }
Small f28(S19 p0, float p1, S11 p2, float p3, int16_t p4, S3 p5, S7 p6, int16_t p7, S6 p8) { static Small result = {0}; return result; }
S10 f29(int64_t p0, S6 p1, S19 p2) { static S10 result = {0}; return result; }
void * f30(float p0, void * p1, double p2, double p3, S10 p4, uint8_t p5, double p6, S5 p7, S10 p8) { static void * result = {0}; return result; }
S14 f31(double p0, int64_t p1, S8 p2, int16_t p3) { static S14 result = {0}; return result; }
S3 f32(_Bool p0, S13 p1, S6 p2) { static S3 result = {0}; return result; }
S9 f33(Signed p0, uint8_t p1, _Bool p2) { static S9 result = {0}; return result; }
S9 f34(S1 p0, int32_t p1, S1 p2, S6 p3, S16 p4) { static S9 result = {0}; return result; }
int64_t f35(S5 p0, uint8_t p1, uint64_t p2, S0 p3, double p4, S21 p5, S0 p6, int16_t p7) { static int64_t result = {0}; return result; }
_Bool f36(S11 p0, S6 p1, S4 p2, S11 p3, S22 p4, S16 p5, uint64_t p6, S8 p7, S20 p8) { static _Bool result = {0}; return result; }
S18 f37(int16_t p0, S11 p1, int8_t p2, S17 p3) { static S18 result = {0}; return result; }
S5 f38(S7 p0, S11 p1, int32_t p2) { static S5 result = {0}; return result; }
S19 f39(S4 p0, uint64_t p1, S3 p2, S16 p3, S3 p4, S10 p5, S4 p6, S9 p7, S2 p8) { static S19 result = {0}; return result; }
S8 f40(_Bool p0, S10 p1) { static S8 result = {0}; return result; }
S3 f41(S23 p0, S20 p1) { static S3 result = {0}; return result; }
S21 f42(S19 p0, int8_t p1, S3 p2, S2 p3, Small p4, S11 p5) { static S21 result = {0}; return result; }
S2 f43(S4 p0, S13 p1, S12 p2, S12 p3, Small p4, S16 p5, S14 p6, double p7, uint32_t p8) { static S2 result = {0}; return result; }
uint8_t f44(S23 p0, S5 p1, uint32_t p2, void * p3, S3 p4, Signed p5, _Bool p6, float p7) { static uint8_t result = {0}; return result; }
void * f45(void) { static void * result = {0}; return result; }
S15 f46(S23 p0, int32_t p1, S13 p2, S10 p3, S20 p4, _Bool p5, S8 p6) { static S15 result = {0}; return result; }
double f47(void * p0, float p1, int8_t p2, int64_t p3, S11 p4, Signed p5) { static double result = {0}; return result; }
S17 f48(S13 p0, uint16_t p1, S19 p2, void * p3, uint64_t p4, S13 p5, float p6, S13 p7) { static S17 result = {0}; return result; }
double f49(S22 p0, S4 p1, S12 p2, S23 p3, S16 p4, S11 p5, S19 p6, S12 p7) { static double result = {0}; return result; }
S1 f50(S12 p0, S0 p1, void * p2, S1 p3, S17 p4, S15 p5, void * p6) { static S1 result = {0}; return result; }
uint32_t f51(int32_t p0, S2 p1, void * p2, S1 p3, S5 p4, S4 p5, S18 p6) { static uint32_t result = {0}; return result; }
S8 f52(float p0, Signed p1) { static S8 result = {0}; return result; }
S10 f53(Small p0, int32_t p1) { static S10 result = {0}; return result; }
S10 f54(S5 p0, S18 p1, S13 p2, S10 p3, uint16_t p4, Small p5) { static S10 result = {0}; return result; }
S6 f55(S21 p0, uint8_t p1, S20 p2, S8 p3, S14 p4, int8_t p5) { static S6 result = {0}; return result; }
S22 f56(S8 p0, S10 p1, S18 p2, S18 p3) { static S22 result = {0}; return result; }
S11 f57(S15 p0, Signed p1, S1 p2) { static S11 result = {0}; return result; }
S23 f58(uint8_t p0, S8 p1, S5 p2, S9 p3, double p4, S13 p5, float p6) { static S23 result = {0}; return result; }
S13 f59(uint8_t p0, S9 p1, S21 p2, S20 p3, uint8_t p4, uint32_t p5, S11 p6, float p7) { static S13 result = {0}; return result; }
typedef struct { } Empty;
typedef struct { uint8_t a; Empty e; } HasEmpty;
void complex_argument(_Complex float a) { (void)a; }
__fp16 *half_pointer(void) { return 0; }
void empty_argument(Empty a, int32_t b) { (void)a; (void)b; }
void (*const table[])(void) = {
    (void (*)(void))f0, (void (*)(void))f1, (void (*)(void))f2, (void (*)(void))f3,
    (void (*)(void))f4, (void (*)(void))f5, (void (*)(void))f6, (void (*)(void))f7,
    (void (*)(void))f8, (void (*)(void))f9, (void (*)(void))f10, (void (*)(void))f11,
    (void (*)(void))f12, (void (*)(void))f13, (void (*)(void))f14, (void (*)(void))f15,
    (void (*)(void))f16, (void (*)(void))f17, (void (*)(void))f18, (void (*)(void))f19,
    (void (*)(void))f20, (void (*)(void))f21, (void (*)(void))f22, (void (*)(void))f23,
    (void (*)(void))f24, (void (*)(void))f25, (void (*)(void))f26, (void (*)(void))f27,
    (void (*)(void))f28, (void (*)(void))f29, (void (*)(void))f30, (void (*)(void))f31,
    (void (*)(void))f32, (void (*)(void))f33, (void (*)(void))f34, (void (*)(void))f35,
    (void (*)(void))f36, (void (*)(void))f37, (void (*)(void))f38, (void (*)(void))f39,
    (void (*)(void))f40, (void (*)(void))f41, (void (*)(void))f42, (void (*)(void))f43,
    (void (*)(void))f44, (void (*)(void))f45, (void (*)(void))f46, (void (*)(void))f47,
    (void (*)(void))f48, (void (*)(void))f49, (void (*)(void))f50, (void (*)(void))f51,
    (void (*)(void))f52, (void (*)(void))f53, (void (*)(void))f54, (void (*)(void))f55,
    (void (*)(void))f56, (void (*)(void))f57, (void (*)(void))f58, (void (*)(void))f59,
    (void (*)(void))complex_argument, (void (*)(void))half_pointer, (void (*)(void))empty_argument,
};
void _start(void) { table[0](); }

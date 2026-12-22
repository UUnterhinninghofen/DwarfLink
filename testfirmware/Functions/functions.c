/* Firmware for the RPC test: functions with the usual kinds of parameters. Nothing in it calls them. */
#include <stdbool.h>
#include "dwarflink_rpc.h"

typedef enum { MODE_STOP, MODE_RUN, MODE_FAULT = -1 } Mode_t;
typedef struct { float kp, ki, kd; } Pid_t;
typedef struct { int32_t id; double value; char name[8]; } Record_t;
typedef struct { double x, y; } Point_t;
typedef struct { uint8_t bytes[12]; } Block_t;
typedef union { uint32_t word; uint8_t bytes[4]; } Word_t;

DWARFLINK_RPC_SERVER(rpc);
Pid_t pid = {1.0f, 0.5f, 0.0f};
int32_t calls;
volatile uint32_t idle;

int32_t add(int32_t a, int32_t b) { return a + b; }
void count(void) { calls++; }
int8_t negate(int8_t value) { return (int8_t)-value; }
bool is_running(Mode_t mode) { return mode == MODE_RUN; }
Mode_t fail(void) { return MODE_FAULT; }
int64_t mix(uint8_t a, int64_t b, float c, double d, uint16_t e, int64_t f) { return a + b + (int64_t)c + (int64_t)d + e + f; }
Pid_t scale(Pid_t p, float factor) { p.kp *= factor; p.ki *= factor; p.kd *= factor; return p; }
Record_t make_record(int32_t id, double value, const char *name)
{
    Record_t r = {id, value, {0}};
    for (int i = 0; i < 7 && name[i]; i++) r.name[i] = name[i];
    return r;
}
uint32_t sum(const uint16_t *values, uint32_t length)
{
    uint32_t s = 0;
    while (length--) s += *values++;
    return s;
}
void sort(int32_t *values, uint32_t length)
{
    for (uint32_t i = 0; i < length; i++)
        for (uint32_t k = i + 1; k < length; k++)
            if (values[k] < values[i]) { int32_t t = values[i]; values[i] = values[k]; values[k] = t; }
}
void set_pid(const Pid_t *value) { pid = *value; }
float *kp_of(Pid_t *p) { return &p->kp; }
int32_t apply(int32_t (*f)(int32_t, int32_t), int32_t a, int32_t b) { return f(a, b); }
int32_t print(const char *format, ...) { return format[0]; }
/* The point is passed in registers with hard float, the block partly on the stack. */
double spread(float a, Point_t p, float b, int32_t c, int32_t d, Block_t block, uint8_t e) { return a + p.x + p.y + b + c + d + block.bytes[0] + block.bytes[11] + e; }
Word_t swap(Word_t w) { uint8_t b = w.bytes[0]; w.bytes[0] = w.bytes[3]; w.bytes[3] = b; return w; }
Point_t mirror(Point_t p) { Point_t r = {p.y, p.x}; return r; }
static int32_t twice(int32_t value) { return 2 * value; }
/* gcc -O2 merges these two and describes only one of them with an address. */
int32_t first_of_two(int32_t a) { return a * 7 + 3; }
int32_t second_of_two(int32_t a) { return a * 7 + 3; }
__attribute__((noreturn)) void halt(void) { for (;;) idle++; }
void hang(void) { for (;;) idle++; }

int32_t nested(void) { return dwarflink_rpc_poll(&rpc); }
int32_t removed(void) { return 1; }

DWARFLINK_RPC_KEEP(add);
DWARFLINK_RPC_KEEP(count);
DWARFLINK_RPC_KEEP(negate);
DWARFLINK_RPC_KEEP(is_running);
DWARFLINK_RPC_KEEP(fail);
DWARFLINK_RPC_KEEP(mix);
DWARFLINK_RPC_KEEP(scale);
DWARFLINK_RPC_KEEP(make_record);
DWARFLINK_RPC_KEEP(sum);
DWARFLINK_RPC_KEEP(sort);
DWARFLINK_RPC_KEEP(set_pid);
DWARFLINK_RPC_KEEP(kp_of);
DWARFLINK_RPC_KEEP(apply);
DWARFLINK_RPC_KEEP(print);
DWARFLINK_RPC_KEEP(spread);
DWARFLINK_RPC_KEEP(swap);
DWARFLINK_RPC_KEEP(mirror);
DWARFLINK_RPC_KEEP(twice);
DWARFLINK_RPC_KEEP(first_of_two);
DWARFLINK_RPC_KEEP(second_of_two);
DWARFLINK_RPC_KEEP(halt);
DWARFLINK_RPC_KEEP(hang);
DWARFLINK_RPC_KEEP(nested);

int main(void)
{
    for (;;) { idle++; dwarflink_rpc_poll(&rpc); }
}

__attribute__((naked)) void _start(void)
{
#ifdef __ARM_PCS_VFP
    __asm volatile("ldr r0, =0xE000ED88\n ldr r1, [r0]\n orr r1, r1, #0xF00000\n str r1, [r0]\n dsb\n isb\n");
#endif
    __asm volatile("bl main\n");
}

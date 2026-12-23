/*
 * Test program for DwarfLink on Linux. It takes the place of the firmware: LiveCheck starts it, reads and writes its
 * variables in the running process, and gives commands on the standard input:
 *
 *   report  prints "path address size" for the variables, as the compiler knows them
 *   step    changes the variables
 *   check   prints "ok", or "wrong: ..." for each variable that does not have the value that LiveCheck writes
 *   quit    ends the program
 *
 * Every answer ends with a line "done".
 */
#include <stdio.h>
#include <string.h>
#include "types.h"

static void on_event(void) { tick++; }

struct Device device = {
    .speed = 1.5f, .pole_pairs = 7, .mode = MODE_RUN, .pid = { 0.5f, 0.25f, 1e100 },
    .flags = { .enable = 1, .prescaler = 33, .trim = -5, .count = 0xBEEF, .wide = 0x123456789AULL },
    .raw = { .word = 0x3F800000 }, .samples = { 1, 2, 3, 4, 5, 6, 7, 65535 },
    .matrix = { { 1, 2, 3 }, { -1, -2, -128 } }, .code = 0x12345678,
    .active_pid = &device.pid, .callback = on_event, .name = "x86",
};
struct Device devices[2] = { [1] = { .speed = -2.5f, .mode = MODE_FAULT, .name = "second" } };
uint32_t tick;
bool ready = true;
char letter = 'A';
signed char signed_char = -100;
unsigned char unsigned_char = 200;
short short_value = -30000;
unsigned short unsigned_short = 60000;
int int_value = -2000000000;
unsigned int unsigned_int = 4000000000u;
/* 32 bits with -m32, 64 bits otherwise. */
long long_value = -2000000000L;
unsigned long unsigned_long = 4000000000ul;
long long long_long = INT64_MIN;
unsigned long long unsigned_long_long = UINT64_MAX;
float float_value = 3.25f;
double double_value = -1.0 / 3.0;
const uint8_t table[4] = { 10, 20, 30, 40 };
float grid[3][4] = { { 0.5f }, { 0, 0, 7.5f }, { 0, 0, 0, -1.0f } };
Packet_t packet = { .id = 1, .value = 0xCAFEBABE, .low = 5, .middle = 1025, .high = 2 };
struct Node second_node = { 2, NULL };
struct Node first_node = { 1, &second_node };
struct Node *list = &first_node;
struct Node **list_pointer = &list;
const char *text = "text in .rodata";
_Atomic int atomic_value = 11;
/* Neither has a fixed address or a .NET type; the generator must cope with them. */
_Thread_local int thread_value = 5;
long double extended = 1.25L;
static int32_t counter = 1000;

/* Not inlined, because clang then no longer says to which function "calls" belongs (PLAN.md, section 6). */
static __attribute__((noinline)) uint32_t next_call(void)
{
    static uint32_t calls = 100;
    return ++calls;
}

void report(const char *path, const volatile void *address, unsigned long size)
{
    printf("%s 0x%lx %lu\n", path, (unsigned long)address, size);
}

static int wrong(const char *what)
{
    printf("wrong: %s\n", what);
    return 1;
}

#define CHECK(condition) ((condition) ? 0 : wrong(#condition))

static int main_check(void)
{
    int errors = 0;
    errors += CHECK(device.speed == 12.5f);
    errors += CHECK(device.mode == MODE_FAULT);
    errors += CHECK(device.pid.limit == -2.5);
    /* The neighbours in the same bytes must keep their values. */
    errors += CHECK(device.flags.enable == 1 && device.flags.prescaler == 63 && device.flags.trim == -16);
    errors += CHECK(device.flags.count == 0xBEEF && device.flags.wide == 0xFEDCBA9876ULL);
    errors += CHECK(device.raw.real == -1.0f);
    errors += CHECK(device.samples[0] == 1 && device.samples[3] == 1234 && device.samples[4] == 5);
    errors += CHECK(device.matrix[1][2] == 99 && device.matrix[1][1] == -2);
    errors += CHECK(device.code_low == 0x5678 && device.code_high == 0xABCD);
    errors += CHECK(strcmp(devices[1].name, "second") == 0 && devices[1].speed == 8.0f);
    errors += CHECK(!ready && letter == 'z' && signed_char == -128 && unsigned_char == 255);
    errors += CHECK(short_value == -1 && unsigned_short == 1 && int_value == 123456789 && unsigned_int == 1u);
    errors += CHECK(long_value == -5 && unsigned_long == 6 && long_long == 1LL << 40 && unsigned_long_long == 1ULL << 63);
    errors += CHECK(float_value == -0.5f && double_value == 1e-300 && grid[1][2] == 2.0f && grid[2][3] == -1.0f);
    errors += CHECK(packet.id == 1 && packet.value == 0x01020304 && packet.low == 5 && packet.middle == 2046 && packet.high == 2);
    errors += CHECK(first_node.next == &first_node && second_node.value == 77);
    errors += CHECK(atomic_value == 12 && counter == -1);
    return errors;
}

static void step(void)
{
    tick += 10;
    counter++;
    device.speed *= 2.0f;
    device.flags.count++;
    device.samples[7]++;
    device.callback();
    next_call();
    thread_value++;
    extended *= 2;
    sensors_step();
}

int main(void)
{
    char command[32];
    while (fgets(command, sizeof command, stdin)) {
        if (strcmp(command, "step\n") == 0) {
            step();
        } else if (strcmp(command, "check\n") == 0) {
            if (main_check() + sensors_check() == 0)
                puts("ok");
        } else if (strcmp(command, "report\n") == 0) {
            REPORT("main.device", device);
            REPORT("main.device.pole_pairs", device.pole_pairs);
            REPORT("main.device.pid.limit", device.pid.limit);
            REPORT("main.device.flags", device.flags);
            REPORT("main.device.samples", device.samples);
            REPORT("main.device.matrix", device.matrix);
            REPORT("main.device.code_high", device.code_high);
            REPORT("main.device.active_pid", device.active_pid);
            REPORT("main.device.name", device.name);
            REPORT("main.devices", devices);
            REPORT("main.tick", tick);
            REPORT("main.long_value", long_value);
            REPORT("main.long_long", long_long);
            REPORT("main.double_value", double_value);
            REPORT("main.table", table);
            REPORT("main.grid", grid);
            REPORT("main.packet.value", packet.value);
            REPORT("main.list_pointer", list_pointer);
            REPORT("main.atomic_value", atomic_value);
            REPORT("main.text", text);
            REPORT("main.extended", extended);
            REPORT("main.counter", counter);
            sensors_report();
        } else {
            break;
        }
        puts("done");
        fflush(stdout);
    }
    return 0;
}

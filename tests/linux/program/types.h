/* Types of the test program: the type scope of version 1 (PLAN.md, D8) as gcc and clang lay it out on x86. */
#ifndef TYPES_H
#define TYPES_H

#include <stdbool.h>
#include <stdint.h>

typedef enum { MODE_FAULT = -1, MODE_OFF = 0, MODE_IDLE = 1, MODE_RUN = 2 } Mode_t;

typedef struct { float kp; float ki; double limit; } Pid_t;

typedef struct {
    uint32_t enable : 1;
    uint32_t prescaler : 6;
    int32_t trim : 5;
    uint32_t : 4;
    uint32_t count : 16;
    uint64_t wide : 40;
} Flags_t;

/* Packed: the bit fields and the integer are not aligned. */
typedef struct __attribute__((packed)) {
    uint8_t id;
    uint32_t value;
#ifdef EVEN_BITS
    uint8_t padding;
#endif
    uint16_t low : 3;
    uint16_t middle : 11;
    uint16_t high : 2;
} Packet_t;

typedef union { uint32_t word; uint8_t bytes[4]; float real; } Raw_t;

struct Node { int32_t value; struct Node *next; };

struct Device {
    volatile float speed;
    const int16_t pole_pairs;
    Mode_t mode;
    Pid_t pid;
    Flags_t flags;
    Raw_t raw;
    uint16_t samples[8];
    int8_t matrix[2][3];
    union { uint32_t code; struct { uint16_t code_low; uint16_t code_high; }; };
    Pid_t *active_pid;
    void (*callback)(void);
    char name[12];
};

extern struct Device device;
extern uint32_t tick;

void sensors_step(void);
int sensors_check(void);
void sensors_report(void);

/* Prints the path of a variable as DwarfLink names it, with the address and size that the compiler uses. */
#define REPORT(path, object) report(path, (const volatile void *)&(object), sizeof(object))
void report(const char *path, const volatile void *address, unsigned long size);

#endif

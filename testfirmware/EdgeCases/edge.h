#include <stdint.h>
/* Only defined in first.c; second.c sees the declaration alone. */
struct Owner;
struct Node { int32_t value; struct Node *next; struct Owner *owner; };
/* Bit fields across byte borders; the order of the bits depends on the byte order of the target. */
typedef struct { uint16_t low : 3; uint16_t middle : 9; int16_t high : 4; uint8_t after; } Bits_t;
typedef struct { uint8_t length; uint16_t data[]; } Packet_t;
typedef struct { union { uint32_t word; uint8_t bytes[4]; }; const char *label; } Tagged_t;

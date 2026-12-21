#include "edge.h"
struct Owner { struct Node *first; uint8_t count; };
/* Same name as in second.c, different layout. */
struct Local { uint8_t a; uint8_t b; };
struct Node first_node;
struct Owner owner = { &first_node, 1 };
struct Local local_first;
Bits_t bits = { 5, 300, -3, 7 };
Packet_t *packet;
Tagged_t tagged = { { 0x01020304 }, "label" };
struct { uint8_t x; } *anonymous_target;
extern const uint32_t declared_first[];
const uint32_t declared_first[5] = { 1, 2, 3, 4, 5 };
typedef uint8_t Matrix_t[2][3];
Matrix_t matrices[4];
enum { PLAIN_A, PLAIN_B = 7 } plain_enum;
typedef enum { WIDE_NEGATIVE = -300, WIDE_POSITIVE = 40000 } Wide_t;
Wide_t wide;
void *untyped;
int (*const handler)(int) = 0;
_Thread_local int thread_local_value = 3;
static inline __attribute__((always_inline)) int count_up(int step) {
    static int inlined_static;
    inlined_static += step;
    return inlined_static;
}
int use(int n) {
    if (n > 1) { static uint8_t repeated = 1; repeated += n; n += repeated; }
    else { static uint16_t repeated = 2; repeated += n; n += repeated; }
    return n + count_up(n) + count_up(1) + thread_local_value;
}
extern int second(int n);
void _start(void) { use(second(2)); for (;;) { } }

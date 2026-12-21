#include "types.h"
uint32_t shared_counter;
Pid_t speed_pid = { 0.5f, 0.01f, 0.0f, 0.0f };
struct Motor *motor_ref;
typedef struct { uint8_t a; uint16_t b; } Pair_t;
Pair_t pair;

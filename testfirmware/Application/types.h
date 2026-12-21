#include <stdint.h>
#include <stdbool.h>
typedef enum { MODE_OFF = 0, MODE_IDLE = 1, MODE_RUN = 2, MODE_FAULT = -1 } Mode_t;
typedef enum { LED_RED = 1, LED_GREEN = 2, LED_BLUE = 200 } Led_t;
typedef struct { float kp; float ki; float kd; float integral; } Pid_t;
typedef struct {
    uint32_t enable : 1;
    uint32_t dir    : 1;
    uint32_t prescaler : 6;
    int32_t  trim   : 5;
    uint32_t        : 3;
    uint32_t count  : 16;
} Flags_t;
typedef union { uint32_t word; uint8_t bytes[4]; float f; } Raw_t;
struct Motor {
    volatile float speed;
    const int16_t pole_pairs;
    Mode_t mode;
    Pid_t pid;
    Flags_t flags;
    Raw_t raw;
    uint16_t samples[8];
    int8_t matrix[2][3];
    struct { uint8_t a; uint16_t b; } anon;
    Pid_t *active_pid;
    void (*callback)(void);
    char name[12];
};

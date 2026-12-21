#include "edge.h"
struct Local { uint32_t c; };
struct Node second_node;
struct Owner *owner_ref;
struct Local local_second;
int second(int n) { second_node.value += n; return second_node.value; }

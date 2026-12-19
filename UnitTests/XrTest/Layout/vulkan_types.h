/* SPDX-License-Identifier: MIT OR Apache-2.0 */
/* The few Vulkan types a platform header of OpenXR names, with the sizes Vulkan gives them on a 64-bit target: handles of the
 * dispatchable kind are pointers, handles of the other kind are 64-bit integers, enums and flag sets are 32 bits, and the
 * create-info structures are only ever pointed to, so they stay incomplete. */
#ifndef FLUXION_XR_VULKAN_TYPES_H
#define FLUXION_XR_VULKAN_TYPES_H

#include <stdint.h>

typedef struct VkInstance_T *VkInstance;
typedef struct VkPhysicalDevice_T *VkPhysicalDevice;
typedef struct VkDevice_T *VkDevice;
typedef uint64_t VkImage;

typedef int32_t VkResult;
typedef int32_t VkFormat;
typedef int32_t VkFilter;
typedef int32_t VkComponentSwizzle;
typedef int32_t VkSamplerMipmapMode;
typedef int32_t VkSamplerAddressMode;
typedef uint32_t VkImageCreateFlags;
typedef uint32_t VkImageUsageFlags;

typedef struct VkInstanceCreateInfo VkInstanceCreateInfo;
typedef struct VkDeviceCreateInfo VkDeviceCreateInfo;
typedef struct VkAllocationCallbacks VkAllocationCallbacks;

typedef void (*PFN_vkVoidFunction)(void);
typedef PFN_vkVoidFunction (*PFN_vkGetInstanceProcAddr)(VkInstance instance, const char *name);

#endif

"""Registry of Blender prop builders."""

from prop_forge.blender_core.props import explosion_lamp, seismograph, steel_cabinet, wall_breaker

PROP_REGISTRY = {
    "wall_breaker": (wall_breaker.build, "Prop_WallBreakerBody"),
    "seismograph": (seismograph.build, "Prop_SeismographBody"),
    "explosion_lamp": (explosion_lamp.build, "Prop_LampBody"),
    "steel_cabinet": (steel_cabinet.build, "Prop_SteelCabinetBody"),
}

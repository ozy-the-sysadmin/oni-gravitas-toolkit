# HairstyleContent: a Duplicant content mod made for Dupery (a personalities.json and anims whose hair_<x> and
# hat_hair_<x> symbols are hairstyles) works without Dupery: its Duplicants are offered by the Printing Pod, wearing its
# hairstyles. Without the feature the Printing Pod never offers them.
#
# The launch installs and enables tools/acceptance/mods/HairstyleTestPack, a content mod with one Duplicant, Testa, and
# one hairstyle; its make.cs writes the hairstyle's anim (a plain square, no art) when the launch starts. Its content is
# registered whatever the option, so a colony keeps its Duplicants' looks: the second scenario holds with the option off
# by design and has no control run.
@with-mod:HairstyleTestPack
Feature: Hairstyle and Duplicant mods without Dupery

  @option:HairstyleContent
  Scenario: The Printing Pod offers the hairstyle mod's Duplicants, wearing its hairstyle
    When the player looks through 400 Duplicant offers at the Printing Pod
    Then some of the offers are the hairstyle mod's Duplicants, wearing its hairstyle

  @option:HairstyleContent @no-control
  Scenario: A printed Duplicant of the hairstyle mod is drawn with its hairstyle
    Given a lab
    And the hairstyle mod's Duplicant Testa in the lab
    Then the Duplicant is drawn with the hairstyle mod's hairstyle

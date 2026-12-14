#!/bin/bash

# Remove this line to run without admin/developer mode and copy files instead of symlink
export MSYS=winsymlinks:nativestrict


##############################################################
### Run this script to download Godot binaries             ###
###  - Requires Admin or Developer Mode to create symlinks ###
##############################################################

godot_root="../.godot"
platform="win64"
zip_ext="zip"
exe_ext="exe"

declare -A symlinks=(
    #["Godot 4"]="4.8-stable"
    ["Godot 4 (stable)"]="4.8-stable"
    ["Godot 3 (stable)"]="3.6.3-stable"
)


##################
##### UTILS ######
##################

godot_source="https://github.com/godotengine/godot-builds/releases/download/%s/Godot_v%s_mono_$platform.$zip_ext"

pause() {
  if [[ $- == *i* ]]; then
    read -n1 -rsp "Press any key to continue..."
  fi
}

valid_symlink() {
  local link_name="$1"
  local target_path="$2"

  if [ -L "$link_name" ] && [ "$(readlink "$link_name")" == "$target_path" ]; then
    return 0; #TRUE
  fi
  return 1; #FALSE
}

create_symlink() {
  local working_dir="$1"
  local link_name="$2"
  local target_path="$3"

  (
    cd "$working_dir" || exit 1
    if valid_symlink "$link_name" "$target_path"; then
      return
    fi
    echo "Creating symlink: $link_name => $target_path"
    rm -f "$link_name"
    ln -sf "$target_path" "$link_name"
  )
}

get_godot() {
  local version="$1"
  local bin_dir="$2"
  local zip_dir="$3"
  local zip_url="$4"
  local zip_path="$5"

  if [ ! -d "$zip_dir" ]; then
    if [ ! -f "$zip_path" ]; then
      echo "Downloading Godot $version..."
      curl -sSLOJ "$zip_url" --output-dir "$bin_dir"
      if [ $? -ne 0 ] || [ ! -s "$zip_path" ]; then
        echo " - Error downloading Godot $version" >&2
        #rm -f "$zip_path"
        return 1; #FALSE
      fi
    fi
    echo "Extracting $zip_path..."
    unzip -q -o "$zip_path" -d "$bin_dir"
    rm -f "$zip_path"
  fi
  return 0; #TRUE
}


#################
##### CORE ######
#################

check() {
  local bin_dir="$1"

  for symlink in "${!symlinks[@]}"; do
    version="${symlinks[$symlink]}"
    zip_url=$(printf "$godot_source" "$version" "$version")
    zip_file=$(basename "$zip_url")
    zip_name=${zip_file%.$zip_ext}
    zip_dir="$bin_dir/$zip_name"
    zip_path="$bin_dir/$zip_file"

    ###########
    # GET GODOT
    get_godot "$version" "$bin_dir" "$zip_dir" "$zip_url" "$zip_path" || continue
    ###########

    if [ -z "$exe_ext" ]; then
      exe_name="$zip_name"
      lnk_name="Godot"
    else
      exe_name="$zip_name.$exe_ext"
      lnk_name="Godot.$exe_ext"
    fi

    #############
    # EXE SYMLINK
    create_symlink "$zip_dir" "$lnk_name" "$exe_name" || continue
    #############

    lnk_name="${symlink}"
    lnk_path=$(realpath --relative-to="$godot_root" "$zip_dir")

    #############
    # DIR SYMLINK
    create_symlink "$godot_root" "$lnk_name" "$lnk_path" || continue
    #############
  done
}

purge() {
  local bin_dir="$1"
  
  for folder in "$bin_dir"/*; do
    if [ -d "$folder" ]; then
      local dir=$(basename "$folder")
      local keep=0

      for version in "${symlinks[@]}"; do
        if [[ "$dir" == *"$version"* ]]; then
          keep=1
          break
        fi
      done

      if [ $keep -eq 0 ]; then
        echo "Removing $dir"
        rm -rf "$folder"
      fi

    fi
  done
}

################
##### MAIN #####
################

main() {
  if [ -z "$godot_root" ]; then godot_root="."; fi
  bin_dir="$godot_root/.bin"
  mkdir -p "$bin_dir"

  check "$bin_dir"
  #purge "$bin_dir"
}


###############
##### END #####
###############

main
pause

//go:build linux

// XLGIOS starts the isolated interpreter from this release, independent of cwd.
package main

import (
	"fmt"
	"os"
	"path/filepath"
	"syscall"
)

func main() {
	exe, err := os.Executable()
	if err != nil {
		panic(err)
	}
	root := filepath.Join(filepath.Dir(exe), "lib")
	py := filepath.Join(root, "python", "bin", "python3.13")
	args := []string{py, "-I", "-B", "-X", "utf8", filepath.Join(root, "src", "start.py")}
	os.Setenv("XLGIOS_LAUNCHER", exe)
	err = syscall.Exec(py, append(args, os.Args[1:]...), os.Environ())
	fmt.Fprintln(os.Stderr, "Cannot start the bundled Python runtime:", err)
	os.Exit(1)
}
